# Development

This page is the developer reference for building, testing, packaging, and deploying Blasphemous Editor Mode, and for the CI checks that gate a change. It also maps the project layout and points to the architecture documents. Start with the [README](../README.md) for installation and the [GLOSSARY](../GLOSSARY.md) for the project terms.

## Project layout

| Path | Contents |
| --- | --- |
| `Blasphemous.EditorMode/Main.cs` | BepInEx plugin entry. Logs the target profile, evaluates the dependency gate, and creates the editor only when the dependencies are compatible. |
| `Blasphemous.EditorMode/EditorMode.cs` | `BlasMod` entry that wires the editor subsystems and owns the active editor session. |
| `Blasphemous.EditorMode/Content/` | Content Catalog, creator metadata, creator source probe, and the catalog controller and action router. |
| `Blasphemous.EditorMode/Editing/` | Level Edit Session, edit command history, page controller, and the Level Export workflow. |
| `Blasphemous.EditorMode/Framework/` | Level Framework adapter, contract, opaque property handling, and the snapshot store and reloader. |
| `Blasphemous.EditorMode/Lifecycle/` | Blasphemous lifecycle bridge, Room Identity, activation policy, recovery session, and the runtime state captured on entry. |
| `Blasphemous.EditorMode/Runtime/` | Runtime Placement markers, Original Object baseline capture, live projection, path resolution, and screen coordinate mapping. |
| `Blasphemous.EditorMode/Diagnostics/` | ApplyReport and its surfaces, status text composition, the dependency gate, and the acceptance gates. |
| `Blasphemous.EditorMode/Localization/` | Editor localization seam, localization keys, fallback text, and the ModdingAPI localization handler. |
| `Blasphemous.EditorMode/Components/` | Unity UI components: editor widget, panels, the history panel presenter, labels, and font selection. |
| `Blasphemous.EditorMode/HarmonyPatches/` | Harmony patches for Level Framework modifiers and the debug hitbox window. |
| `Blasphemous.EditorMode.Tests/` | xUnit test project for the domain, adapters, and GUI text. |
| `resources/` | Package resources: `data/Editor Mode/cursor.png` and `localization/Editor Mode.txt`. |
| `tools/` | `verify-docs.ps1` and the GUI English allowlists. |
| `docs/` | User walkthrough, design documents, ADRs, and the agent workflow. |

## Prerequisites

- Windows.
- .NET SDK 10. Verify the installed SDK with `dotnet --version`; CI uses `10.0.x`.
- The game and a modded installation are only needed to run or deploy the mod. A deployment-disabled build does not need them.

The mod itself targets `net35` and the test project targets `net48`; the same SDK builds both from the solution.

## Build

Restore and build the solution with deployment disabled:

```powershell
dotnet restore Blasphemous.EditorMode.sln
dotnet build Blasphemous.EditorMode.sln -c Release -p:DeployToGame=false
```

`DeployToGame` defaults to `false` in `Blasphemous.EditorMode/Blasphemous.EditorMode.csproj:15`, so a normal build never writes to a game directory. The plugin assembly is `Blasphemous.EditorMode/bin/Release/EditorMode.dll`.

## Package output

The build stages the plugin and resources under `obj` and then writes two publish artifacts: the package directory `publish/EditorMode/` and the archive `publish/EditorMode.zip`. The archive contains exactly the directory's files, without test assemblies or project files. A package build produces:

```text
publish/EditorMode/
├── plugins/
│   └── EditorMode.dll
├── data/
│   └── Editor Mode/
│       └── cursor.png
└── localization/
    └── Editor Mode.txt
```

The layout comes from `Blasphemous.EditorMode/Blasphemous.EditorMode.csproj`: `resources/data` and `resources/localization` are copied as-is, and the plugin assembly goes under `plugins/`. [ADR-0011](adr/0011-publish-the-development-package-as-a-directory-and-an-archive.md) records why the package ships as both a directory and an archive.

## Tests

Build first, then run the test project without rebuilding:

```powershell
dotnet test Blasphemous.EditorMode.Tests/Blasphemous.EditorMode.Tests.csproj -c Release --no-build
```

CI runs the same command with a TRX logger and parses the result counters. It fails when zero tests execute or when any test fails, so a skipped or empty run does not pass. The tests do not need the game or a modded installation.

## Formatting

CI verifies formatting without changing files:

```powershell
dotnet format whitespace Blasphemous.EditorMode.sln --no-restore --verify-no-changes
dotnet format style Blasphemous.EditorMode.sln --no-restore --severity warn --verify-no-changes
```

`dotnet_format.bat` applies the same two categories instead of verifying them, then runs an additional local pass for info-level diagnostics. Use the `--verify-no-changes` commands to reproduce the CI result.

## Deploy to the game

Deployment is opt-in and copies into an existing Modding directory:

```powershell
dotnet build Blasphemous.EditorMode.sln -c Release -p:DeployToGame=true -p:DevFolder="<existing Modding directory>"
```

`DevFolder` must already exist; the build stops with an actionable error when it does not (`Blasphemous.EditorMode.csproj:42`). Only the plugin and resource files are copied, using the same `plugins/`, `data/`, and `localization/` layout as the package. Do not commit a local game path.

## CI workflows

| Workflow | File | Trigger | Checks |
| --- | --- | --- | --- |
| Build | [.github/workflows/build.yml](../.github/workflows/build.yml) | Push to `main` or `test-ci` | Restore and required solution projects; `DeployToGame` defaults to false and a no-write probe stays empty; Release build; xUnit with the TRX counter rule; whitespace and style; canonical ZIP entries and SHA-256. |
| PR Validation | [.github/workflows/pr-validation.yml](../.github/workflows/pr-validation.yml) | Pull request opened, synchronized, or reopened | Job `xUnit and package`: no-write probe, xUnit with the TRX counter rule, deployment-disabled Release build, exactly one NuGet package, canonical ZIP entries. Job `Formatting`: whitespace and style. |
| Release | [.github/workflows/release.yml](../.github/workflows/release.yml) | Push of any tag | SemVer tag and `main` ancestry; canonical gate (build, test, format, package, no-write and deploy probes); release ZIP and NuGet package validation; draft GitHub Release and NuGet publication. |
| Discord | [.github/workflows/discord.yml](../.github/workflows/discord.yml) | Release published, non-draft and non-prerelease | Requires the `WEBHOOK_URL` secret and posts the release notification. |

The Build and Release workflows also verify that the canonical ZIP contains exactly `plugins/EditorMode.dll` plus the files under `resources/data` and `resources/localization`.

## Documentation checks

Validate links and anchors in the README, the other root Markdown pages, and every page under `docs/`, plus the README section order and title:

```powershell
powershell -ExecutionPolicy Bypass -File tools/verify-docs.ps1
```

The default mode skips the media checks and reports them as `SKIP` lines. Pass `-IncludeMedia` for the strict check. Strict mode requires every media file the pages embed — the seven required captures (`hero.gif`, `catalog-place.gif`, `transform.gif`, `properties.gif`, `original-objects.gif`, `localization.gif`, `diagnostics.png`) and the two optional captures (`history.gif`, `import-export.gif`) — and rejects unresolved media placeholder comments. The script is read-only: it never writes to the repository; machine-local `*.local.md` overlays are not scanned.

| Exit code | Meaning |
| --- | --- |
| `0` | All enabled checks passed. |
| `1` | One or more checks failed; each failure is printed as a `FAIL` line. |
| `2` | Usage or precondition error, such as a missing repository root. |

## Architecture and design documents

The domain terms are defined in [GLOSSARY.md](../GLOSSARY.md). Architecture decisions are recorded per decision in [docs/adr/](adr/).

| Document | Purpose |
| --- | --- |
| [Blasphemous Room Lifecycle](blasphemous-room-lifecycle.md) | Maps room load and unload callbacks to the Room Overlay lifecycle and its cleanup rules. |
| [Blasphemous Editor Mode state guard](blasphemous-editor-state-guard.md) | Describes the runtime state captured on entry and restored on exit. |
| [Blasphemous Level Framework Contract](blasphemous-framework-contract.md) | Records the Level Framework contract and the runtime creator inventory. |
| [Blasphemous Target Profile](blasphemous-target-profile.md) | Lists the target versions and the dependency policy. |
| [Architect to Blasphemous technical overview](architect-blasphemous-technical-overview.md) | Records the architecture and implementation plan for the port. |

## Verified with

Verified on 2026-12-11 (Asia/Shanghai) on Windows 11 Home 26H2 (`10.0.26300`) with .NET SDK `10.0.401`.

| Command | Result |
| --- | --- |
| `dotnet --version` | `10.0.401` |
| `dotnet restore Blasphemous.EditorMode.sln` | Exit `0`; both projects restored. |
| `dotnet build Blasphemous.EditorMode.sln -c Release -p:DeployToGame=false` | `Build succeeded.` `0 Error(s)`; two pre-existing `CS0169` warnings. |
| `dotnet test Blasphemous.EditorMode.Tests/Blasphemous.EditorMode.Tests.csproj -c Release --no-build` | `Failed: 0, Passed: 799, Skipped: 0, Total: 799`. |
| `dotnet format whitespace Blasphemous.EditorMode.sln --no-restore --verify-no-changes` | Exit `0`. |
| `dotnet format style Blasphemous.EditorMode.sln --no-restore --severity warn --verify-no-changes` | Exit `0`. |
| Package inspection of `publish/EditorMode/` and `publish/EditorMode.zip` | Three files: `plugins/EditorMode.dll`, `data/Editor Mode/cursor.png`, `localization/Editor Mode.txt`. |
| Deploy build with `-p:DeployToGame=true -p:DevFolder=<temporary directory>` | Exit `0`; the same three files were copied into the temporary directory, which was then removed. |
| `powershell -ExecutionPolicy Bypass -File tools/verify-docs.ps1` | `0 failure(s)`, 31 Markdown files scanned, exit `0`. |

The captures under `docs/readme/` were added on 2026-12-15; `powershell -ExecutionPolicy Bypass -File tools/verify-docs.ps1 -IncludeMedia` then reported `0 failure(s)`, 31 Markdown files scanned, exit `0`.
