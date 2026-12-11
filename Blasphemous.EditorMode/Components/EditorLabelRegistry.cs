using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;

namespace Blasphemous.EditorMode.Components;

/// <summary>
/// Keeps widget labels as localization keys and resolves them on every refresh pass.
/// </summary>
/// <remarks>
/// The widget registers a label once, when it builds the component, and never stores the text it
/// draws. <see cref="ResolveAll"/> is the only writer, so already-drawn text becomes correct after
/// a language change without rebuilding the widget. Registration order is stable and re-registering
/// a target replaces its key in place, which is how the page toggle caption follows the active page
/// without gaining a second registration; <see cref="Unregister"/> hands a target back to text the
/// editor composes itself, such as the recovery report message. Every resolved answer is written
/// through <see cref="EditorLocalizationFallback"/>, so a key the handler could not resolve draws
/// the handler's own <c>LOC_ERROR</c> placeholder and never the raw key.
/// </remarks>
internal sealed class EditorLabelRegistry
{
    private readonly List<Registration> _registrations = [];

    /// <summary>Registers a target, or replaces the key of the target already registered.</summary>
    internal void Register(ITextLabelTarget target, string key)
    {
        if (target == null || string.IsNullOrEmpty(key))
            return;

        int index = IndexOf(target);
        if (index >= 0)
        {
            _registrations[index].Key = key;
            return;
        }

        _registrations.Add(new Registration(target, key));
    }

    /// <summary>Stops resolving the target, leaving its current text in place.</summary>
    internal void Unregister(ITextLabelTarget target)
    {
        int index = IndexOf(target);
        if (index >= 0)
            _registrations.RemoveAt(index);
    }

    /// <summary>Resolves every registered key and writes it to its target.</summary>
    internal void ResolveAll(IEditorLocalization localization)
    {
        for (int index = 0; index < _registrations.Count; index++)
        {
            Registration registration = _registrations[index];
            registration.Target.SetLabelText(
                EditorLocalizationFallback.Sanitize(
                    registration.Key,
                    Resolve(localization, registration.Key)));
        }
    }

    private static string Resolve(IEditorLocalization localization, string key)
    {
        if (localization == null)
            return null;

        try
        {
            return localization.Localize(key);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private int IndexOf(ITextLabelTarget target)
    {
        for (int index = 0; index < _registrations.Count; index++)
        {
            if (ReferenceEquals(_registrations[index].Target, target))
                return index;
        }

        return -1;
    }

    private sealed class Registration
    {
        internal Registration(ITextLabelTarget target, string key)
        {
            Target = target;
            Key = key;
        }

        internal ITextLabelTarget Target { get; }

        internal string Key { get; set; }
    }
}