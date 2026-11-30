using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FFXIVSubmarineLedger.Application.Localization;
using FFXIVSubmarineLedger.Domain.Settings;
using FFXIVSubmarineLedger.Desktop.Localization;
using Xunit;

namespace FFXIVSubmarineLedger.Desktop.Tests;

/// <summary>
/// UI string bindings must refresh on a runtime language switch — a user reported "still Chinese
/// after switching to Japanese" because this path was never verified: only "starting in Japanese" was.
/// </summary>
[Collection(LocalizationCollection.Name)]
public sealed class LocalizationBindingTests
{
    [AvaloniaFact]
    public void TextBoundThroughTrFollowsLanguageSwitch()
    {
        var block = new TextBlock();
        block.Bind(TextBlock.TextProperty, (BindingBase)new TrExtension("nav.settings").ProvideValue(null!));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("设置", block.Text);

        Loc.Instance.SetLanguage("ja");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("設定", block.Text);

        Loc.Instance.SetLanguage(ItemDisplayLanguage.Fallback);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("设置", block.Text);
    }
}
