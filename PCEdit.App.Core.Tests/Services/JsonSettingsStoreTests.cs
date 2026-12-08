using PCEdit.App.Core.Models;
using PCEdit.App.Core.Services;

namespace PCEdit.App.Core.Tests.Services;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"pcedit-settings-{Guid.NewGuid():N}");

    private string SettingsPath => Path.Combine(_directory, "PCEdit", "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void ASavedSetting_IsReadBackByANewStore()
    {
        new JsonSettingsStore(SettingsPath).SaveCulture("fr");

        Assert.Equal("fr", new JsonSettingsStore(SettingsPath).GetSavedCulture());
    }

    [Fact]
    public void TwoStores_ChangingDifferentSettings_BothSurvive()
    {
        // Two PCEdit windows: each used to rewrite the whole file from the snapshot it took at
        // startup, wiping whatever the other had saved since (issue #100).
        var first = new JsonSettingsStore(SettingsPath);
        var second = new JsonSettingsStore(SettingsPath);

        first.SaveCulture("de");
        second.SaveStackingMode(StackingMode.Always);

        var reopened = new JsonSettingsStore(SettingsPath);
        Assert.Equal("de", reopened.GetSavedCulture());
        Assert.Equal(StackingMode.Always, reopened.GetStackingMode());
    }

    [Fact]
    public void AWrite_LeavesOnlyTheSettingsFile()
    {
        new JsonSettingsStore(SettingsPath).Acknowledge();

        Assert.Equal([SettingsPath], Directory.GetFiles(Path.GetDirectoryName(SettingsPath)!));
    }

    [Fact]
    public void AnUnreadableFile_FallsBackToDefaults_AndTheNextWriteReplacesIt()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, "{ not json");

        var store = new JsonSettingsStore(SettingsPath);
        Assert.Null(store.GetSavedCulture());
        Assert.False(store.HasAcknowledged);

        store.SaveCulture("it");
        Assert.Equal("it", new JsonSettingsStore(SettingsPath).GetSavedCulture());
    }

    [Fact]
    public void AFileSavedWithAByteOrderMark_IsStillRead()
    {
        // Some editors add one when the file is edited by hand. Reading it as broken would
        // bring the disclaimer back and reset the language.
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, """{ "UiCulture": "pl" }""", new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        Assert.Equal("pl", new JsonSettingsStore(SettingsPath).GetSavedCulture());
    }

    [Fact]
    public void AWriteThatFails_IsReported_AndTheSettingStillAppliesForNow()
    {
        // A file where the settings folder should be: the write cannot succeed.
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "PCEdit"), "in the way");
        var store = new JsonSettingsStore(SettingsPath);
        var failures = 0;
        store.WriteFailed += (_, _) => failures++;

        store.SaveCulture("fr");

        Assert.Equal(1, failures);
        Assert.Equal("fr", store.GetSavedCulture());
    }

    [Fact]
    public void AWriteThatSucceeds_ReportsNothing()
    {
        var store = new JsonSettingsStore(SettingsPath);
        var failures = 0;
        store.WriteFailed += (_, _) => failures++;

        store.SaveCulture("fr");

        Assert.Equal(0, failures);
    }

    // The file format is a contract with every earlier version of PCEdit, which reads and writes
    // the same file: these pin it exactly as v1.8.10 wrote and read it (issue #182).
    [Fact]
    public void TheFileWritten_IsExactlyWhatEarlierVersionsWrote()
    {
        new JsonSettingsStore(SettingsPath).SaveCulture("fr");

        var nl = Environment.NewLine;
        Assert.Equal(
            "{" + nl + "  \"UiCulture\": \"fr\"," + nl + "  \"DisclaimerAckVersion\": 0," + nl + "  \"StackingMode\": null" + nl + "}",
            File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void AnEarlierVersionsFile_WithABomAndAnUnknownKey_IsRead()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(
            SettingsPath,
            "{\n  \"UiCulture\": \"de\",\n  \"DisclaimerAckVersion\": 99,\n  \"StackingMode\": \"Always\",\n  \"Later\": [1]\n}",
            new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var store = new JsonSettingsStore(SettingsPath);

        Assert.Equal("de", store.GetSavedCulture());
        Assert.True(store.HasAcknowledged);
        Assert.Equal(StackingMode.Always, store.GetStackingMode());
    }

    [Fact]
    public void KeyNames_AreMatchedCaseSensitively_AsBefore()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, "{\"uiCulture\": \"de\"}");

        Assert.Null(new JsonSettingsStore(SettingsPath).GetSavedCulture());
    }
}
