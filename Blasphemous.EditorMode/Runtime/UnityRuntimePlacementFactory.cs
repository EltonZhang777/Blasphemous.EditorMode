using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Framework;
using Blasphemous.Framework.Levels;
using Blasphemous.Framework.Levels.Modifiers;
using Blasphemous.ModdingAPI;
using Framework.Managers;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Tools.Level.Layout;
using UnityEngine;

namespace Blasphemous.EditorMode.Runtime;

/// <summary>Creates and adopts owned Unity projections from the base Framework registry.</summary>
internal sealed class UnityRuntimePlacementFactory :
    IRuntimePlacementFactory,
    IRuntimePlacementSourceFactory,
    IRuntimePlacementConditionFilter,
    IRuntimePlacementAdopter,
    IRuntimePlacementAdoptionPass
{
    private readonly Func<Transform> _holderProvider;
    private readonly bool _verboseDiagnostics;
    private readonly Action<string, string> _creatorLookupFailed;
    private bool _adoptionPassActive;
    private Transform _adoptionPassHolder;
    private Dictionary<string, Dictionary<string, Queue<RuntimePlacementMarker>>> _adoptionMarkers;

    internal UnityRuntimePlacementFactory(
        Func<Transform> holderProvider,
        bool verboseDiagnostics,
        Action<string, string> creatorLookupFailed = null)
    {
        _holderProvider = holderProvider ?? FindCurrentObjectHolder;
        _verboseDiagnostics = verboseDiagnostics;
        _creatorLookupFailed = creatorLookupFailed;
    }

    public void BeginAdoptionPass()
    {
        _adoptionPassHolder = _holderProvider();
        _adoptionMarkers = BuildFrameworkMarkerLookup(_adoptionPassHolder);
        _adoptionPassActive = true;
    }

    public void EndAdoptionPass()
    {
        _adoptionPassActive = false;
        _adoptionPassHolder = null;
        _adoptionMarkers = null;
    }

    public IRuntimePlacementHandle Create(PlacementRecord placement)
    {
        if (placement == null)
        {
            throw new ArgumentNullException(nameof(placement));
        }

        if (!RuntimeCreatorRegistry.TryGet(placement.Type, out ObjectCreator creator, out string error))
        {
            throw new InvalidOperationException(error);
        }

        if (creator.Loader == null)
        {
            throw new InvalidOperationException(
                "Creator '" + placement.Type + "' has no loaded source object. "
                + "Select the creator in the Content Catalog to load its source.");
        }

        CreatorSourceProbeResult source = CreatorSourceProbe.Inspect(
            () => creator.Loader.Result,
            value => value is UnityEngine.Object unityObject && unityObject == null);
        if (source.State != CreatorSourceProbeState.Ready || source.Source == null)
        {
            throw new InvalidOperationException(
                source.FailureReason
                ?? "Creator '" + placement.Type + "' has no loaded source object. "
                    + "Select the creator in the Content Catalog to load its source.");
        }

        return Create(placement, creator, source.Source);
    }

    public IRuntimePlacementHandle Create(PlacementRecord placement, object source)
    {
        if (placement == null)
            throw new ArgumentNullException(nameof(placement));

        if (!RuntimeCreatorRegistry.TryGet(placement.Type, out ObjectCreator creator, out string error))
            throw new InvalidOperationException(error);

        return Create(placement, creator, source);
    }

    private IRuntimePlacementHandle Create(
        PlacementRecord placement,
        ObjectCreator creator,
        object source)
    {
        if (source is not UnityEngine.Object sourceObject || sourceObject == null)
        {
            throw new InvalidOperationException(
                "Creator '" + placement.Type + "' has no loaded source object. "
                + "Select the creator in the Content Catalog to load its source.");
        }

        Transform holder = _holderProvider() ?? throw new InvalidOperationException("Current LevelInitializer object holder is unavailable.");
        GameObject clone = null;
        try
        {
            clone = UnityEngine.Object.Instantiate(sourceObject, holder) as GameObject
                ?? throw new InvalidOperationException(
                    "Creator '" + placement.Type + "' source is not a GameObject.");
            UnityRuntimePlacementHandle handle = new(
                placement.Id,
                placement.Type,
                clone,
                creator);
            if (!handle.TryApply(placement, out string applyError))
            {
                throw new InvalidOperationException(applyError ?? "Runtime projection rejected the placement.");
            }

            MarkEditorProjection(clone, placement);
            return handle;
        }
        catch
        {
            if (clone != null)
            {
                UnityEngine.Object.Destroy(clone);
            }
            throw;
        }
    }

    public bool TryAdopt(
        PlacementRecord placement,
        out IRuntimePlacementHandle handle,
        out string error)
    {
        handle = null;
        error = null;
        if (placement == null)
        {
            error = "Placement is required.";
            return false;
        }

        ResolveCreatorForFallback(
            placement.Type,
            out ObjectCreator creator,
            out string creatorLookupFailure);

        Transform holder = _adoptionPassActive ? _adoptionPassHolder : _holderProvider();
        if (holder == null)
        {
            error = "Current LevelInitializer object holder is unavailable.";
            return false;
        }

        Dictionary<string, Dictionary<string, Queue<RuntimePlacementMarker>>> lookup =
            _adoptionPassActive ? _adoptionMarkers : BuildFrameworkMarkerLookup(holder);
        if (!TryTakeMatchingMarker(lookup, holder, placement, out RuntimePlacementMarker marker))
        {
            return false;
        }

        UnityRuntimePlacementHandle adopted = new(
            placement.Id,
            placement.Type,
            marker.gameObject,
            creator,
            creatorLookupFailure);
        if (!adopted.TryApply(placement, out string applyError))
        {
            error = applyError ?? "Framework projection rejected adoption.";
            return false;
        }

        MarkEditorProjection(marker.gameObject, placement);
        handle = adopted;
        return true;
    }

    private static Dictionary<string, Dictionary<string, Queue<RuntimePlacementMarker>>> BuildFrameworkMarkerLookup(
        Transform holder)
    {
        Dictionary<string, Dictionary<string, Queue<RuntimePlacementMarker>>> lookup =
            new(
                StringComparer.OrdinalIgnoreCase);
        if (holder == null)
        {
            return lookup;
        }

        RuntimePlacementMarker[] markers = UnityEngine.Object.FindObjectsOfType<RuntimePlacementMarker>();
        foreach (RuntimePlacementMarker marker in markers)
        {
            if (marker == null || marker.transform == null
                || !marker.transform.IsChildOf(holder)
                || !string.Equals(marker.Source, "Framework", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrEmpty(marker.PlacementId)
                || string.IsNullOrEmpty(marker.Type))
            {
                continue;
            }

            if (!lookup.TryGetValue(marker.PlacementId, out Dictionary<string, Queue<RuntimePlacementMarker>> byType))
            {
                byType = FrameworkMarkerRouting.CreateCreatorTypeBuckets<Queue<RuntimePlacementMarker>>();
                lookup.Add(marker.PlacementId, byType);
            }

            if (!byType.TryGetValue(marker.Type, out Queue<RuntimePlacementMarker> matchingMarkers))
            {
                matchingMarkers = new Queue<RuntimePlacementMarker>();
                byType.Add(marker.Type, matchingMarkers);
            }

            matchingMarkers.Enqueue(marker);
        }

        return lookup;
    }

    private static bool TryTakeMatchingMarker(
        Dictionary<string, Dictionary<string, Queue<RuntimePlacementMarker>>> lookup,
        Transform holder,
        PlacementRecord placement,
        out RuntimePlacementMarker marker)
    {
        marker = null;
        if (lookup == null)
        {
            return false;
        }

        if (!FrameworkMarkerRouting.TryGetCreatorTypeBuckets(
                lookup,
                placement.Id,
                placement.Type,
                out Queue<RuntimePlacementMarker> candidates))
        {
            return false;
        }

        while (candidates.Count > 0)
        {
            RuntimePlacementMarker candidate = candidates.Dequeue();
            if (candidate == null || candidate.transform == null
                || !candidate.transform.IsChildOf(holder)
                || !string.Equals(candidate.Source, "Framework", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(candidate.PlacementId, placement.Id, StringComparison.OrdinalIgnoreCase)
                || !FrameworkMarkerRouting.AreExactCreatorTypes(candidate.Type, placement.Type))
            {
                continue;
            }

            marker = candidate;
            break;
        }

        if (candidates.Count == 0)
        {
            if (lookup.TryGetValue(placement.Id, out Dictionary<string, Queue<RuntimePlacementMarker>> byType))
                byType.Remove(placement.Type);
            if (byType != null && byType.Count == 0)
            {
                lookup.Remove(placement.Id);
            }
        }

        return marker != null;
    }

    public bool ShouldProject(PlacementRecord placement, out string reason)
    {
        reason = null;
        if (placement == null || string.IsNullOrEmpty(placement.Condition))
        {
            return true;
        }

        int colon = placement.Condition.IndexOf(':');
        if (colon <= 0 || colon == placement.Condition.Length - 1)
        {
            reason = "Condition is malformed.";
            return false;
        }

        string kind = placement.Condition.Substring(0, colon);
        string value = placement.Condition.Substring(colon + 1);
        try
        {
            switch (kind)
            {
                case "flag":
                    return Core.Events.GetFlag(value);
                case "penitence":
                    return Core.PenitenceManager.GetCurrentPenitence() != null
                        && Core.PenitenceManager.GetCurrentPenitence().Id == value;
                case "gamemode":
                    return Core.GameModeManager.CheckGameModeActive(value);
                default:
                    reason = "Condition kind is unsupported: " + kind;
                    return false;
            }
        }
        catch (Exception exception)
        {
            reason = "Condition evaluation failed: " + exception.Message;
            return false;
        }
    }

    internal bool TryFindAllAtScreenPoint(
        Vector2 screenPoint,
        out IList<IRuntimePlacementHandle> handles,
        out string error)
    {
        handles = new IRuntimePlacementHandle[0];
        error = null;
        Transform holder = _holderProvider();
        if (holder == null)
        {
            error = "Current LevelInitializer object holder is unavailable.";
            return false;
        }

        Camera camera = Camera.main;
        if (camera == null)
        {
            error = "Main camera is unavailable.";
            return false;
        }

        Vector2 cameraPixels = UnityScreenCoordinateMapper.ToCameraPixels(camera, screenPoint);
        Vector3 world = UnityScreenCoordinateMapper.ToWorldPosition(camera, cameraPixels);
        Ray screenRay = camera.ScreenPointToRay(cameraPixels);
        IList<RuntimePlacementMarker> markers = FindMarkersAtScreenPoint(
            holder,
            new Vector2(world.x, world.y),
            screenRay);
        if (_verboseDiagnostics)
        {
            string targetTextureSize = camera.targetTexture == null
                ? "<none>"
                : camera.targetTexture.width + "x" + camera.targetTexture.height;
            ModLog.Debug(
                "[DIAG] PICK_HIT_TEST screenPosition=" + screenPoint
                + " cameraPixelPosition=" + cameraPixels
                + " screenSize=" + Screen.width + "x" + Screen.height
                + " targetTextureSize=" + targetTextureSize
                + " worldPosition=" + world
                + " camera=" + camera.name
                + " orthographic=" + camera.orthographic
                + " pixelRect=" + camera.pixelRect
                + " rayOrigin=" + screenRay.origin
                + " rayDirection=" + screenRay.direction
                + " result=" + DescribeMarkers(markers));
        }
        if (markers.Count == 0)
            return false;

        List<IRuntimePlacementHandle> found = [];
        List<string> rejected = [];
        foreach (RuntimePlacementMarker marker in markers)
        {
            if (!RuntimeCreatorRegistry.TryGet(marker.Type, out ObjectCreator creator, out string creatorError))
            {
                rejected.Add(marker.Type + ": " + creatorError);
                continue;
            }

            found.Add(new UnityRuntimePlacementHandle(
                marker.PlacementId,
                marker.Type,
                marker.gameObject,
                creator));
        }

        if (found.Count == 0)
        {
            error = rejected.Count == 0
                ? null
                : "Overlapping editor projections could not resolve their creators: "
                    + string.Join("; ", rejected.ToArray());
            return false;
        }

        handles = found;
        return true;
    }

    private void ResolveCreatorForFallback(
        string type,
        out ObjectCreator creator,
        out string creatorLookupFailure)
    {
        if (RuntimeCreatorRegistry.TryGet(type, out creator, out string error))
        {
            creatorLookupFailure = null;
            return;
        }

        creator = null;
        creatorLookupFailure =
            "Creator '" + type + "' could not be resolved; transform-only fallback is active "
            + "and its creator-specific modifier is unavailable. " + error;
        try
        {
            _creatorLookupFailed?.Invoke(type, creatorLookupFailure);
        }
        catch (Exception callbackError)
        {
            ModLog.Warn("Creator lookup failure could not update the content catalog: " + callbackError.Message);
        }
    }

    private static void MarkEditorProjection(GameObject obj, PlacementRecord placement)
    {
        RuntimePlacementMarker marker = obj.GetComponent<RuntimePlacementMarker>() ?? obj.AddComponent<RuntimePlacementMarker>();
        marker.PlacementId = placement.Id;
        marker.Type = placement.Type;
        marker.Source = "EditorMode";
    }

    private static IList<RuntimePlacementMarker> FindMarkersAtScreenPoint(
        Transform holder,
        Vector2 worldPoint,
        Ray screenRay)
    {
        List<RuntimePlacementMarker> markers = [];
        HashSet<string> identities = new(StringComparer.OrdinalIgnoreCase);
        Collider2D[] hits = Physics2D.OverlapPointAll(worldPoint);
        foreach (Collider2D hit in hits)
        {
            RuntimePlacementMarker marker = hit?.GetComponentInParent<RuntimePlacementMarker>();
            if (IsSelectableMarker(marker, holder))
                AddMarker(markers, identities, marker);
        }

        RuntimePlacementMarker[] candidates = holder.GetComponentsInChildren<RuntimePlacementMarker>(true);
        foreach (RuntimePlacementMarker marker in candidates)
        {
            if (!IsSelectableMarker(marker, holder))
            {
                continue;
            }
            Renderer[] renderers = marker.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                continue;
            }

            foreach (Renderer renderer in renderers)
            {
                if (renderer == null)
                {
                    continue;
                }

                bool rayHit = renderer.enabled
                    && renderer.gameObject.activeInHierarchy
                    && renderer.bounds.IntersectRay(screenRay);
                if (rayHit)
                {
                    AddMarker(markers, identities, marker);
                    break;
                }
            }
        }

        return markers;
    }

    private static void AddMarker(
        List<RuntimePlacementMarker> markers,
        HashSet<string> identities,
        RuntimePlacementMarker marker)
    {
        string identity = marker.Type + "/" + marker.PlacementId;
        if (identities.Add(identity))
            markers.Add(marker);
    }

    private static string DescribeMarkers(IList<RuntimePlacementMarker> markers)
    {
        if (markers == null || markers.Count == 0)
            return "<none>";

        string[] identities = new string[markers.Count];
        for (int index = 0; index < markers.Count; index++)
            identities[index] = markers[index].Type + "/" + markers[index].PlacementId;
        return string.Join(", ", identities);
    }

    private static bool IsSelectableMarker(RuntimePlacementMarker marker, Transform holder)
    {
        return marker != null
            && marker.transform != null
            && marker.transform.IsChildOf(holder)
            && string.Equals(marker.Source, "EditorMode", StringComparison.OrdinalIgnoreCase);
    }

    private static Transform FindCurrentObjectHolder()
    {
        LevelInitializer initializer = UnityEngine.Object.FindObjectOfType<LevelInitializer>();
        return initializer?.transform;
    }
}

/// <summary>Unity projection for one Editable Overlay Placement.</summary>
internal sealed class UnityRuntimePlacementHandle :
    IRuntimePlacementHandle,
    IRuntimePlacementCreatorFallback
{
    private readonly string _type;
    private readonly ObjectCreator _creator;
    private readonly BaseModifier _baseModifier = new();
    private GameObject _object;

    internal UnityRuntimePlacementHandle(
        string placementId,
        string type,
        GameObject obj,
        ObjectCreator creator,
        string creatorLookupFailure = null)
    {
        PlacementId = placementId;
        _type = type;
        _object = obj;
        _creator = creator;
        CreatorLookupFailure = creatorLookupFailure;
    }

    public string PlacementId { get; }
    public string CreatorLookupFailure { get; }
    public bool IsOriginal { get { return false; } }
    public bool IsAlive { get { return _object != null; } }

    public bool TryApply(PlacementRecord placement, out string error)
    {
        error = null;
        if (!IsAlive)
        {
            error = "Runtime projection is no longer alive.";
            return false;
        }
        if (placement == null
            || !string.Equals(placement.Id, PlacementId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(placement.Type, _type, StringComparison.OrdinalIgnoreCase))
        {
            error = "Placement identity does not match the runtime projection.";
            return false;
        }

        try
        {
            ObjectData data = RuntimeObjectData.Create(placement);
            _baseModifier.Apply(_object, data);
            if (_creator != null && _creator.Modifier != null)
            {
                _creator.Modifier.Apply(_object, data);
            }
            return true;
        }
        catch (Exception exception)
        {
            error = "Runtime projection apply failed: " + exception.Message;
            return false;
        }
    }

    public bool TryDestroy(out string error)
    {
        error = null;
        if (!IsAlive)
        {
            _object = null;
            return true;
        }

        try
        {
            UnityEngine.Object.Destroy(_object);
            _object = null;
            return true;
        }
        catch (Exception exception)
        {
            error = "Runtime projection destroy failed: " + exception.Message;
            return false;
        }
    }
}

/// <summary>Maps the editor record to the Framework's readonly ObjectData DTO.</summary>
internal static class RuntimeObjectData
{
    internal static ObjectData Create(PlacementRecord placement)
    {
        return Create(
            placement.Type,
            placement.Id,
            placement.Transform,
            placement.Condition,
            placement.Properties);
    }

    internal static ObjectData Create(FrameworkObjectData modification)
    {
        return Create(
            modification.Type,
            modification.Id,
            PlacementTransform.FromFramework(modification),
            modification.Condition,
            modification.Properties,
            modification.Scene,
            modification.Path);
    }

    private static ObjectData Create(
        string type,
        string id,
        PlacementTransform transform,
        string condition,
        IEnumerable<string> properties,
        string scene = null,
        string path = null)
    {
        JObject json = new()
        {
            ["type"] = type,
            ["id"] = id,
            ["position"] = Vector(transform.PositionX, transform.PositionY, transform.PositionZ),
            ["rotation"] = Vector(transform.RotationX, transform.RotationY, transform.RotationZ),
            ["scale"] = Vector(transform.ScaleX, transform.ScaleY, transform.ScaleZ),
            ["condition"] = condition,
            ["properties"] = new JArray(properties)
        };
        if (scene != null)
            json["scene"] = scene;
        if (path != null)
            json["path"] = path;
        return json.ToObject<ObjectData>();
    }

    private static JObject Vector(float x, float y, float z)
    {
        return new JObject
        {
            ["x"] = x,
            ["y"] = y,
            ["z"] = z
        };
    }
}

/// <summary>Reflective access to the base Framework's internal creator registry.</summary>
internal static class RuntimeCreatorRegistry
{
    private const BindingFlags StaticNonPublic = BindingFlags.Static | BindingFlags.NonPublic;

    internal static bool TryGet(string type, out ObjectCreator creator, out string error)
    {
        creator = null;
        error = null;
        if (string.IsNullOrEmpty(type))
        {
            error = "Creator type is required.";
            return false;
        }

        try
        {
            PropertyInfo property = typeof(LevelRegister).GetProperty("Creators", StaticNonPublic);
            if (property == null)
            {
                error = "Level Framework creator registry is unavailable.";
                return false;
            }

            if (property.GetValue(null, null) is not System.Collections.IEnumerable entries)
            {
                error = "Level Framework creator registry returned no entries.";
                return false;
            }

            foreach (object entry in entries)
            {
                Type entryType = entry.GetType();
                PropertyInfo key = entryType.GetProperty("Key");
                PropertyInfo value = entryType.GetProperty("Value");
                if (key == null || value == null
                    || !string.Equals(key.GetValue(entry, null) as string, type, StringComparison.Ordinal))
                    continue;

                creator = value.GetValue(entry, null) as ObjectCreator;
                if (creator == null)
                {
                    error = "Creator '" + type + "' has no runtime definition.";
                    return false;
                }

                return true;
            }

            error = "Creator '" + type + "' is not registered by Level Framework.";
            return false;
        }
        catch (Exception exception)
        {
            error = "Level Framework creator lookup failed safely: " + exception.Message;
            return false;
        }
    }
}