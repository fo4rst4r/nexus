using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace Nexus.Tray.Services;

/// <summary>
/// The Nexus voice assistant (wake word "Nexus", orb, Pilot mode), a Python app in D:\Nexus\nexus-assistant.
/// The tray starts it with itself; the assistant keeps one copy only and restarts itself after a crash.
/// </summary>
internal static class AssistantEngine
{
    // shortcut: a fixed install folder (NEXUS_ASSISTANT_DIR overrides), upgrade to a Settings picker if it ever moves
    internal static string Root => Environment.GetEnvironmentVariable("NEXUS_ASSISTANT_DIR") ?? @"D:\Nexus\nexus-assistant";
    private static string Pythonw => Path.Combine(Root, ".venv", "Scripts", "pythonw.exe");

    public static bool Installed => File.Exists(Pythonw);

    /// <summary>Starts the assistant if it isn't running; open also brings up its window.</summary>
    public static bool Start(bool open = false)
    {
        if (!Installed) return false;
        var psi = new ProcessStartInfo(Pythonw) { WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add("-m");
        psi.ArgumentList.Add("ultron.ultron_desktop");
        if (open) psi.ArgumentList.Add("--open");
        try { using var _ = Process.Start(psi); return true; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    // the assistant's local API: only answers this PC (it refuses other hosts and web pages)
    private static readonly HttpClient Http = new() { BaseAddress = new Uri("http://127.0.0.1:8000"), Timeout = TimeSpan.FromSeconds(3) };

    /// <summary>Pilot and Vision mode as the assistant has them; null when it isn't running.</summary>
    public static async Task<(bool Pilot, bool Vision)?> GetModesAsync()
    {
        try
        {
            // client=hud without listening: reads state, leaves queued announcements for the assistant to speak
            using var doc = JsonDocument.Parse(await Http.GetStringAsync("/v1/ultron/events?client=hud"));
            return (doc.RootElement.GetProperty("pilot_on").GetBoolean(), doc.RootElement.GetProperty("vision_on").GetBoolean());
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { return null; }
    }

    /// <summary>Turns "pilot" or "vision" mode on or off; false when the assistant didn't take it.</summary>
    public static async Task<bool> SetModeAsync(string mode, bool on)
    {
        try { using var r = await Http.PostAsync($"/v1/ultron/{mode}?on={(on ? "true" : "false")}", null); return r.IsSuccessStatusCode; }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return false; }
    }
}
