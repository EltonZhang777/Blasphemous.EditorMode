# Localize editor GUI text through the ModdingAPI handler

Status: Accepted.

Editor Mode's widget text was written as English literals at widget construction, so it could not follow the game's selected language. All Editor UI Text now resolves through `BlasMod.LocalizationHandler` at render time instead of being captured when the widget is built, because `Localize` reads the current language code on every call and a language change must not require rebuilding the widget.

The localization file ships at `resources/localization/Editor Mode.txt`, which the existing packaging rule already deploys to `Modding/localization/Editor Mode.txt` - the single path `FileHandler.LoadLocalization` reads. The file must be BOM-free UTF-8: a byte-order mark makes the first line `\uFEFFlang: en`, which never matches the `lang` section header, so every key sample misses and the whole widget falls back to `LOC_ERROR` while the file looks correct. Every packaging assertion that enumerates `resources/data` must also enumerate `resources/localization`, and the "all files in the `data/` directory" wording in [ADR-0006](0006-adopt-local-template-baseline.md) must be corrected when that happens.

Localization keys are surface-first dotted lowercase: `editor.ui.*`, `editor.status.*`, `editor.report.*`, and `editor.history.*` for the history panel. No mod prefix is needed because a localization file is already scoped to one mod. Keys are case-sensitive because the handler stores them in a default-comparison dictionary, and a duplicate key or a duplicate `lang:` section header aborts registration with an exception, so the file's format is load-bearing rather than cosmetic.

Operation identity is separate from operation display text. `ApplyReportSurface` compares `LastOperation` for identity, so only a display name derived from a stable operation id may be localized; the id itself must never become a translated string. Report codes, framework-authored diagnostics copied through `MergeFrameworkDiagnostics`, `out string error` results from pure-logic classes, and creator content metadata remain English by design.

A missing key degrades through the handler's own chain - current language, then the registered default language, then an error log and the literal `LOC_ERROR` - and never throws. Replacing the file location, the key convention, the render-time resolution rule, or the identity-versus-display-text boundary supersedes this decision.
