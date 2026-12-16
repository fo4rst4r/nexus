using System.Windows;

namespace Nexus.Tray;

public partial class App : Application
{
    private const string InstanceName = "Nexus.Tray.SingleInstance";
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showSignal;
    private EventWaitHandle? _askSignal;
    private TrayIcon? _tray;
    private MainWindow? _window;

    /// <summary>True only while quitting from the tray menu; until then closing the window just hides it.</summary>
    public static bool IsQuitting { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Motion.InstallCardHover((Style)FindResource("Card"));
        Accents.LoadSaved();
        // a bug in one view must not close the app: remote control and alerts live in this process
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            Services.VoiceInput.Log("UI error: " + args.Exception);
            _window?.ShowError("Something went wrong on this screen: " + args.Exception.Message);
        };

        // a copy with its own data folder (NEXUS_DATA_DIR) is its own instance: it never hands off to the installed app
        var instance = Services.AppPaths.Overridden
            ? InstanceName + "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Services.AppPaths.Data.ToLowerInvariant())))[..16]
            : InstanceName;
        _instanceMutex = new Mutex(true, instance, out var isFirst);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, instance + ".Show");
        if (!isFirst)
        {
            _showSignal.Set(); // a second launch brings the running window forward instead
            Shutdown();
            return;
        }

        _window = new MainWindow();
        _tray = new TrayIcon(ShowWindow, () => { ShowWindow(); _window.OpenAsk(); }, () => _ = _window.RefreshNowAsync(), () => _ = _window.SignOutAsync(), Quit, () => _ = _window.EmergencyStopAsync());
        _window.Notify = _tray.Notify;
        _window.HiddenToTray += _tray.ShowHiddenHintOnce;

        // wait for "show yourself" from later launches without blocking the UI thread
        ThreadPool.RegisterWaitForSingleObject(_showSignal, (_, _) => Dispatcher.BeginInvoke(ShowWindow), null, Timeout.Infinite, executeOnlyOnce: false);

        // the voice assistant runs inside this app (not in test copies with their own data folder);
        // its orb click and "learn my voice" ask for the Ask page through this event
        if (!Services.AppPaths.Overridden)
        {
            _askSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Services.AssistantEngine.ShowEvent);
            ThreadPool.RegisterWaitForSingleObject(_askSignal, (_, _) => Dispatcher.BeginInvoke(() => { ShowWindow(); _window?.OpenAsk(); }), null, Timeout.Infinite, executeOnlyOnce: false);
            Services.AssistantEngine.Start();
        }

        if (!e.Args.Contains("--tray")) ShowWindow();
        else
        {
            // a handle without showing the window: registers the global shortcuts (Ctrl+Alt+End emergency stop) on a hidden start
            new System.Windows.Interop.WindowInteropHelper(_window).EnsureHandle();
            _ = _window.StartSessionAsync(); // hidden start still signs in, so tracking and the wake word run
        }
    }

    private void ShowWindow()
    {
        if (_window is null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void Quit()
    {
        IsQuitting = true;
        if (!Services.AppPaths.Overridden) Services.AssistantEngine.Stop(); // the voice assistant quits with the app
        _window?.Close();
        _tray?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _showSignal?.Dispose();
        if (_instanceMutex is not null)
        {
            try { _instanceMutex.ReleaseMutex(); } catch (ApplicationException) { }
            _instanceMutex.Dispose();
        }
        base.OnExit(e);
    }
}
