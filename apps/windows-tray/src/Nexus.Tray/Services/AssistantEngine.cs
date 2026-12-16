using System.Diagnostics;
using System.IO;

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
}
