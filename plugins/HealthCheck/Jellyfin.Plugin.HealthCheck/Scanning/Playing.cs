using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using MediaBrowser.Controller.Session;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>Whether someone is watching right now, and how to hold a program meanwhile.</summary>
public class Playing
{
    private readonly ISessionManager _sessions;

    /// <summary>Initializes a new instance of the <see cref="Playing"/> class.</summary>
    /// <param name="sessions">Jellyfin's sessions.</param>
    public Playing(ISessionManager sessions) => _sessions = sessions;

    /// <summary>Gets a value indicating whether something is playing, on any device, and not paused.</summary>
    public bool Now
    {
        get
        {
            try
            {
                return _sessions.Sessions.Any(s => s.NowPlayingItem is not null && s.PlayState?.IsPaused != true);
            }
            catch (InvalidOperationException)
            {
                return false; // the list changed while it was read: asked again in a moment
            }
        }
    }

    /// <summary>Stops a program where it is, or lets it go on. It keeps its place: nothing is read or worked out meanwhile.</summary>
    /// <param name="process">The program.</param>
    /// <param name="stop">True to stop it, false to let it go on.</param>
    /// <returns>False when the system doesn't allow it.</returns>
    internal static bool Hold(Process process, bool stop)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return (stop ? NtSuspendProcess(process.Handle) : NtResumeProcess(process.Handle)) == 0;
            }

            // SIGSTOP and SIGCONT have other numbers on macOS and BSD.
            var linux = OperatingSystem.IsLinux();
            return Kill(process.Id, stop ? (linux ? 19 : 17) : (linux ? 18 : 19)) == 0;
        }
        catch (Exception e) when (e is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    [DllImport("libc", EntryPoint = "kill")]
    private static extern int Kill(int pid, int signal);

    [DllImport("ntdll.dll")]
    private static extern int NtSuspendProcess(IntPtr process);

    [DllImport("ntdll.dll")]
    private static extern int NtResumeProcess(IntPtr process);
}
