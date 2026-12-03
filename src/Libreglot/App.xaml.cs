using Libreglot.Application.Accounts;

namespace Libreglot;

public partial class App : Microsoft.Maui.Controls.Application
{
    private readonly AccountSession _session;

    public App(AccountSession session)
    {
        _session = session;
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new MainPage()) { Title = "Libreglot" };
        // Back in the foreground: pick up what other devices did meanwhile.
        window.Resumed += (_, _) => _ = _session.SyncAsync();
        return window;
    }
}
