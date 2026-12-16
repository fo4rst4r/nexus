using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace Nexus.Tray.Services;

/// <summary>
/// The Nexus voice assistant (wake word "Nexus", orb, Pilot and Vision mode), a Python engine in D:\Nexus\nexus-assistant.
/// It runs embedded: no window or tray icon of its own; its screen is the Ask page (MainWindow.AssistantHud.cs).
/// Named events link the two: ShowEvent (engine asks for the Ask page), QuitEvent (this app quits it).
/// </summary>
internal static class AssistantEngine
{
    internal const string ShowEvent = @"Local\NexusTray.Ask";
    private const string QuitEvent = @"Local\NexusAssistant.Quit";

    // shortcut: a fixed install folder (NEXUS_ASSISTANT_DIR overrides), upgrade to a Settings picker if it ever moves
    internal static string Root => Environment.GetEnvironmentVariable("NEXUS_ASSISTANT_DIR") ?? @"D:\Nexus\nexus-assistant";
    private static string Pythonw => Path.Combine(Root, ".venv", "Scripts", "pythonw.exe");
    // the engine writes its API and HUD addresses here (it moves ports when another app holds 8000/5173)
    private static string UrlFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".openjarvis", "hud-url.txt");

    public static bool Installed => File.Exists(Pythonw);

    /// <summary>Starts the engine if it isn't running (it keeps one copy only and restarts itself after a crash).</summary>
    public static bool Start()
    {
        if (!Installed) return false;
        var psi = new ProcessStartInfo(Pythonw) { WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("-m");
        psi.ArgumentList.Add("ultron.ultron_desktop");
        psi.Environment["NEXUS_EMBEDDED"] = "1";
        try { using var _ = Process.Start(psi); return true; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    /// <summary>Asks the engine to shut down (voice, server, HUD) the way its own Quit did.</summary>
    public static void Stop()
    {
        if (EventWaitHandle.TryOpenExisting(QuitEvent, out var quit)) using (quit) quit.Set();
    }

    private static string[] Urls()
    {
        try { var l = File.ReadAllLines(UrlFile); if (l.Length >= 2) return l; } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return ["http://127.0.0.1:8000", "http://localhost:5173/ultron"];
    }

    public static string HudUrl => Urls()[1].Trim();
    private static string Api => Urls()[0].Trim();

    // the engine's local API only answers this PC (it refuses other hosts and web pages)
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };

    public static async Task<bool> HudUpAsync()
    {
        try { using var r = await Http.GetAsync(HudUrl); return r.IsSuccessStatusCode; }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return false; }
    }

    /// <summary>Pilot and Vision mode as the engine has them; null when it isn't running.</summary>
    public static async Task<(bool Pilot, bool Vision)?> GetModesAsync()
    {
        try
        {
            // client=hud without listening: reads state, leaves queued announcements for the engine to speak
            using var doc = JsonDocument.Parse(await Http.GetStringAsync(Api + "/v1/ultron/events?client=hud"));
            return (doc.RootElement.GetProperty("pilot_on").GetBoolean(), doc.RootElement.GetProperty("vision_on").GetBoolean());
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { return null; }
    }

    /// <summary>Turns "pilot" or "vision" mode on or off; false when the engine didn't take it.</summary>
    public static async Task<bool> SetModeAsync(string mode, bool on)
    {
        try { using var r = await Http.PostAsync($"{Api}/v1/ultron/{mode}?on={(on ? "true" : "false")}", null); return r.IsSuccessStatusCode; }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return false; }
    }
}
