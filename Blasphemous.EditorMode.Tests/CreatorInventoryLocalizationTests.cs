using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Locks the creator inventory diagnostics to the shipped localization file: every editor-authored
/// diagnostic exposes a key and a runtime slot, and the catalog resolves them on each snapshot so a
/// language change reaches the panel.
/// </summary>
public sealed class CreatorInventoryLocalizationTests
{
    [Fact]
    public void Registry_entries_expose_keyed_diagnostics_and_an_aggregate_sentence()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[]
            {
                new RuntimeCreatorRegistryEntry("no-loader", false, true),
                new RuntimeCreatorRegistryEntry("no-modifier", true, false)
            });

        Assert.Equal(RuntimeCreatorInventoryState.Ready, inventory.State);
        Assert.Equal(
            LocalizationKeys.ReportMessageCreatorInventorySummary,
            inventory.MessageKey);
        Assert.Equal(new object[] { 2, 2 }, inventory.MessageArguments);

        CreatorInventoryDiagnostic loader = inventory.Diagnostics[0];
        Assert.Equal(ReportCodes.CreatorLoaderMissing, loader.Code);
        Assert.Equal(LocalizationKeys.ReportMessageCreatorLoaderMissing, loader.MessageKey);
        Assert.Equal("no-loader", loader.Detail);
        Assert.Equal(new object[] { "no-loader" }, loader.MessageArguments);
        Assert.Contains("no-loader", loader.Message);

        CreatorInventoryDiagnostic modifier = inventory.Diagnostics[1];
        Assert.Equal(ReportCodes.CreatorModifierMissing, modifier.Code);
        Assert.Equal(LocalizationKeys.ReportMessageCreatorModifierMissing, modifier.MessageKey);
        Assert.Equal("no-modifier", modifier.Detail);
        Assert.Equal(new object[] { "no-modifier" }, modifier.MessageArguments);
    }

    [Fact]
    public void Invalid_registry_entries_expose_the_keyed_skip_diagnostic()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new RuntimeCreatorRegistryEntry[] { null });

        Assert.Equal(RuntimeCreatorInventoryState.Empty, inventory.State);
        Assert.Equal(LocalizationKeys.ReportMessageCreatorInventoryEmpty, inventory.MessageKey);
        Assert.Empty(inventory.MessageArguments);

        CreatorInventoryDiagnostic diagnostic = Assert.Single(inventory.Diagnostics);
        Assert.Equal(ReportCodes.CreatorRegistryEntryInvalid, diagnostic.Code);
        Assert.Equal(
            LocalizationKeys.ReportMessageCreatorRegistryEntryInvalid,
            diagnostic.MessageKey);
        Assert.Null(diagnostic.Detail);
        Assert.Empty(diagnostic.MessageArguments);
    }

    [Fact]
    public void Registry_read_failure_keeps_the_runtime_detail_as_the_slot()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventoryReader.Read(
            () => throw new InvalidOperationException("registry denied"));

        Assert.Equal(RuntimeCreatorInventoryState.Unavailable, inventory.State);
        Assert.Equal(LocalizationKeys.ReportMessageCreatorInventoryFailed, inventory.MessageKey);
        Assert.Equal(new object[] { "registry denied" }, inventory.MessageArguments);

        CreatorInventoryDiagnostic diagnostic = Assert.Single(inventory.Diagnostics);
        Assert.Equal(LocalizationKeys.ReportMessageCreatorInventoryFailed, diagnostic.MessageKey);
        Assert.Equal("registry denied", diagnostic.Detail);
        Assert.StartsWith(
            "Level Framework creator inventory failed safely: ",
            diagnostic.Message);
    }

    [Fact]
    public void External_registry_text_stays_unkeyed()
    {
        RuntimeCreatorInventory inventory =
            RuntimeCreatorInventory.RegistryUnavailable("registry denied");

        Assert.Null(inventory.MessageKey);
        CreatorInventoryDiagnostic diagnostic = Assert.Single(inventory.Diagnostics);
        Assert.Null(diagnostic.MessageKey);
        Assert.Equal("registry denied", diagnostic.Message);
    }

    [Fact]
    public void Empty_registry_details_follow_the_language_change()
    {
        SwitchingSeam seam = new();
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                Array.Empty<RuntimeCreatorRegistryEntry>()),
            localization: seam);

        CreatorCatalogSnapshot english = controller.CreateSnapshot();
        Assert.Contains(
            ShippedText(
                LocalizationFileFixture.EnglishLanguage,
                LocalizationKeys.ReportMessageCreatorInventoryEmpty),
            english.DetailsText);

        seam.Language = LocalizationFileFixture.ChineseLanguage;
        CreatorCatalogSnapshot chinese = controller.CreateSnapshot();
        string chineseSentence = ShippedText(
            LocalizationFileFixture.ChineseLanguage,
            LocalizationKeys.ReportMessageCreatorInventoryEmpty);
        Assert.Contains(chineseSentence, chinese.DetailsText);
        Assert.NotEqual(english.DetailsText, chinese.DetailsText);
    }

    [Fact]
    public void Missing_loader_details_and_the_diagnostic_summary_follow_the_language_change()
    {
        SwitchingSeam seam = new();
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("no-loader", false, true) }),
            localization: seam);

        CreatorCatalogSnapshot english = controller.CreateSnapshot();
        Assert.Contains(
            ResolvedSentence(
                LocalizationFileFixture.EnglishLanguage,
                LocalizationKeys.ReportMessageCreatorLoaderMissing,
                "no-loader"),
            english.DetailsText);

        seam.Language = LocalizationFileFixture.ChineseLanguage;
        CreatorCatalogSnapshot chinese = controller.CreateSnapshot();
        Assert.Contains(
            ResolvedSentence(
                LocalizationFileFixture.ChineseLanguage,
                LocalizationKeys.ReportMessageCreatorLoaderMissing,
                "no-loader"),
            chinese.DetailsText);
        Assert.DoesNotContain(
            "Creator 'no-loader' has no loader; Preview and Place are unavailable.",
            chinese.DetailsText);
    }

    [Fact]
    public void Unavailable_registry_details_draw_the_keyed_failure_in_both_languages()
    {
        SwitchingSeam seam = new();
        CreatorCatalogController controller = new(
            RuntimeCreatorInventoryReader.Read(
                () => throw new InvalidOperationException("registry denied")),
            localization: seam);

        CreatorCatalogSnapshot english = controller.CreateSnapshot();
        Assert.Contains(
            ResolvedSentence(
                LocalizationFileFixture.EnglishLanguage,
                LocalizationKeys.ReportMessageCreatorInventoryFailed,
                "registry denied"),
            english.DetailsText);

        seam.Language = LocalizationFileFixture.ChineseLanguage;
        CreatorCatalogSnapshot chinese = controller.CreateSnapshot();
        Assert.Contains(
            ResolvedSentence(
                LocalizationFileFixture.ChineseLanguage,
                LocalizationKeys.ReportMessageCreatorInventoryFailed,
                "registry denied"),
            chinese.DetailsText);
        Assert.DoesNotContain(
            ResolvedSentence(
                LocalizationFileFixture.EnglishLanguage,
                LocalizationKeys.ReportMessageCreatorInventoryFailed,
                "registry denied"),
            chinese.DetailsText);
    }

    [Fact]
    public void Keyed_inventory_diagnostic_draws_the_shipped_sentence_with_its_slot()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("no-loader", false, true) });
        CreatorInventoryDiagnostic diagnostic = inventory.Diagnostics[0];

        ApplyReport report = new();
        report.WarningKey(
            diagnostic.Code,
            diagnostic.Location,
            diagnostic.Message,
            diagnostic.MessageKey,
            diagnostic.MessageArguments);
        ApplyReportEntry entry = Assert.Single(report.Entries);

        SwitchingSeam seam = new();
        Assert.Equal(
            ResolvedSentence(
                LocalizationFileFixture.EnglishLanguage,
                LocalizationKeys.ReportMessageCreatorLoaderMissing,
                "no-loader"),
            ApplyReportUiTextComposer.MessageBody(seam, entry));

        seam.Language = LocalizationFileFixture.ChineseLanguage;
        Assert.Equal(
            ResolvedSentence(
                LocalizationFileFixture.ChineseLanguage,
                LocalizationKeys.ReportMessageCreatorLoaderMissing,
                "no-loader"),
            ApplyReportUiTextComposer.MessageBody(seam, entry));
    }

    private static string ShippedText(string language, string key)
    {
        return LocalizationFileFixture.ParseShipped().Text(language, key);
    }

    private static string ResolvedSentence(string language, string key, string slot)
    {
        return ShippedText(language, key).Replace("{0}", slot);
    }

    private sealed class SwitchingSeam : IEditorLocalization
    {
        private readonly LocalizationDocument _document =
            LocalizationFileFixture.ParseShipped();

        internal string Language { get; set; } = LocalizationFileFixture.EnglishLanguage;

        public string Localize(string key)
        {
            return _document.Text(Language, key);
        }
    }
}