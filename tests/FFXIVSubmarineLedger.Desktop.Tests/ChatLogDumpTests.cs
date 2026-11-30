using FFXIVSubmarineLedger.Desktop.Services;
using FFXIVSubmarineLedger.Desktop.ViewModels;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// Debug dump behavior: the reader returns the whole accumulated history per call, so if
/// "write only new lines" breaks, the file fills up with the same history over and over.
/// </summary>
public sealed class ChatLogDumpTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "chatdump-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void RepeatedCumulativeReadsWriteOnlyTheNewLines()
    {
        var dump = new ChatLogDump(_folder) { Enabled = true };

        dump.Write(["first", "second"]);
        dump.Write(["first", "second", "third"]);   // full history, one new line
        dump.Write(["first", "second", "third"]);   // no change

        Assert.Equal(3, dump.TotalLines);

        string[] recorded = File.ReadAllLines(dump.CurrentPath!)
            .Where(line => line.StartsWith('['))
            .ToArray();

        Assert.Equal(3, recorded.Length);
        Assert.Contains("third", recorded[2]);
    }

    [Fact]
    public void TheSameLineTwiceIsRecordedTwice()
    {
        var dump = new ChatLogDump(_folder) { Enabled = true };

        dump.Write(["same line"]);
        dump.Write(["same line", "same line"]);

        Assert.Equal(2, dump.TotalLines);
    }

    [Fact]
    public void TogglingTheSettingsSwitchStartsRecording()
    {
        SettingsPageViewModel page = SettingsForm.Build(out ChatLogDump dump);

        Assert.False(dump.Enabled);

        page.DumpChatLog = true;

        Assert.True(dump.Enabled);
    }

    [Fact]
    public void TurningTheSwitchOffLeavesNoFileBehind()
    {
        var dump = new ChatLogDump(_folder);

        Assert.Equal(0, dump.Write(["anything"]));
        Assert.Null(dump.CurrentPath);
        Assert.False(Directory.Exists(_folder));
    }
}
