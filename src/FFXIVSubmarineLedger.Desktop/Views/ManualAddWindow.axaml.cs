using Avalonia.Controls;

namespace FFXIVSubmarineLedger.Desktop.Views;

public partial class ManualAddWindow : Window
{
    public ManualAddWindow() => InitializeComponent();

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        WindowChrome.HideFullScreenButtons(this);
    }
}
