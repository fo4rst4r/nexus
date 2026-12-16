using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Nexus.Tray;

/// <summary>The Ask page shows the voice assistant's own screen (orb, chat, vision camera, voice setup).</summary>
public partial class MainWindow
{
    private WebView2CompositionControl? _hud;
    private TextBlock? _hudStatus;

    /// <summary>Opens the Ask page (the engine's orb click, "learn my voice", the tray menu).</summary>
    public void OpenAsk() => NavAsk.IsChecked = true;

    private void RenderAssistantHud()
    {
        SetHeader("Ask Nexus", "Say \"Nexus\" or type. Pilot mode drives the PC: press Esc twice or move the mouse to stop it.");
        if (_hud is not null) return; // kept alive between pages: the conversation and camera stay put
        _hudStatus = new TextBlock { Text = "Starting the assistant…", Foreground = (System.Windows.Media.Brush)FindResource("Muted"), Margin = new Thickness(4) };
        _hud = new WebView2CompositionControl { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x0F, 0x0F, 0x12), Visibility = Visibility.Hidden };
        AssistantHost.Children.Add(_hudStatus);
        AssistantHost.Children.Add(_hud);
        _ = LoadHudAsync(_hud);
    }

    private async Task LoadHudAsync(WebView2CompositionControl view)
    {
        try { await view.EnsureCoreWebView2Async(await MailRenderer.Environment()); }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            _hudStatus!.Text = "The assistant needs Microsoft Edge WebView2, which isn't available: " + ex.Message;
            return;
        }
        var core = view.CoreWebView2;
        var origin = new Uri(Services.AssistantEngine.HudUrl).GetLeftPart(UriPartial.Authority);
        core.PermissionRequested += (_, e) =>
        {
            // camera (vision mode) and mic only for the assistant's own page
            if ((e.PermissionKind is CoreWebView2PermissionKind.Camera or CoreWebView2PermissionKind.Microphone)
                && e.Uri.StartsWith(origin + "/", StringComparison.OrdinalIgnoreCase))
                e.State = CoreWebView2PermissionState.Allow;
        };
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true; // links open in the browser, not a second app window
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && u.Scheme is "https" or "http")
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
        };
        // the engine's HUD comes up 20-45 s after it starts: wait for it
        for (var i = 0; i < 90 && !await Services.AssistantEngine.HudUpAsync(); i++)
        {
            if (i == 0) Services.AssistantEngine.Start(); // not running (quit from outside or crashed for good): start it
            await Task.Delay(2000);
        }
        var accent = Accents.All.First(p => p.Name == Accents.Current).Accent;
        core.Navigate($"{Services.AssistantEngine.HudUrl}?accent={accent.R:x2}{accent.G:x2}{accent.B:x2}");
        view.Visibility = Visibility.Visible;
        _hudStatus!.Visibility = Visibility.Collapsed;
    }
}
