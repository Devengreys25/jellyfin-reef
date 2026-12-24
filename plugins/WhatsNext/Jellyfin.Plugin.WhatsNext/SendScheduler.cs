using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WhatsNext.Configuration;
using Jellyfin.Plugin.WhatsNext.Newsletter;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WhatsNext;

/// <summary>
/// Sends the emails on the schedule chosen in the settings. It checks only:
/// <list type="bullet">
/// <item>when Jellyfin starts, to send an email that was missed while the server was off;</item>
/// <item>at the scheduled time, to send it on time.</item>
/// </list>
/// In between it sleeps. If a send fails (e.g. the mail server can't be reached) it tries again an hour later, only
/// for who got nothing.
/// </summary>
public sealed class SendScheduler : IHostedService, IDisposable
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromHours(1);
    private static readonly TimeSpan Late = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan NextIsClose = TimeSpan.FromHours(12);

    // Sleep at most a day, then work out the wait again (daylight saving changes, clock adjustments).
    private static readonly TimeSpan LongestSleep = TimeSpan.FromHours(24);

    private readonly ITaskManager _tasks;
    private readonly ILogger<SendScheduler> _logger;
    private readonly CancellationTokenSource _stop = new();
    private readonly object _checkLock = new();
    private CancellationTokenSource? _wake;

    public SendScheduler(ITaskManager tasks, ILogger<SendScheduler> logger)
    {
        _tasks = tasks;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Plugin.Instance is { } plugin)
        {
            plugin.ConfigurationChanged += OnConfigurationChanged;
        }

        _ = Task.Run(LoopAsync, CancellationToken.None);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _stop.Cancel();
        if (Plugin.Instance is { } plugin)
        {
            plugin.ConfigurationChanged -= OnConfigurationChanged;
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _stop.Dispose();
    }

    /// <summary>
    /// True when a scheduled email has not gone out and should be sent now: its time has passed and it
    /// wasn't handled, unless it was missed and the next regular one is only hours away.
    /// </summary>
    internal static bool IsDue(PluginConfiguration cfg, SendState st, DateTime utcNow, DateTime localNow)
    {
        if (st.ScheduleKey != Schedule.Key(cfg) || Schedule.LatestDue(localNow, cfg)?.ToUniversalTime() is not { } due)
        {
            return false;
        }

        if (st.LastDueUtc is { } handled && due <= handled)
        {
            return false;
        }

        var nextIsClose = Schedule.NextSend(localNow, cfg) - localNow < NextIsClose;
        return !(utcNow - due > Late && nextIsClose);
    }

    private async Task LoopAsync()
    {
        try
        {
            // Give Jellyfin time to finish starting (libraries, scheduled tasks) before the startup check.
            await Task.Delay(StartupDelay, _stop.Token).ConfigureAwait(false);
            while (!_stop.IsCancellationRequested)
            {
                RemoveTaskTriggers();
                Check();

                using var wake = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                Volatile.Write(ref _wake, wake);
                try
                {
                    await Task.Delay(TimeToNextCheck(), wake.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
                {
                    // Woken early: the settings were saved. Check again and work out the new wait.
                }
                finally
                {
                    Interlocked.CompareExchange(ref _wake, null, wake);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Saving the settings may change the schedule: wake the loop so it works out the new time.</summary>
    private void OnConfigurationChanged(object? sender, BasePluginConfiguration e)
    {
        try
        {
            Volatile.Read(ref _wake)?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>How long to sleep: until just after the next scheduled time, or until a failed send is retried.</summary>
    private static TimeSpan TimeToNextCheck()
    {
        var cfg = Plugin.Instance?.Configuration;
        if (cfg is null)
        {
            return LongestSleep;
        }

        var localNow = DateTime.Now;
        var wait = Schedule.NextSend(localNow, cfg) - localNow + TimeSpan.FromSeconds(30);
        var st = SendState.Load();
        if (st.PendingDueUtc is not null && st.LastAttemptUtc is { } tried)
        {
            var retry = tried + RetryAfter + TimeSpan.FromSeconds(30) - DateTime.UtcNow;
            if (retry < wait)
            {
                wait = retry;
            }
        }

        if (wait < TimeSpan.FromSeconds(30))
        {
            wait = TimeSpan.FromSeconds(30);
        }

        return wait > LongestSleep ? LongestSleep : wait;
    }

    /// <summary>Starts the send task if a scheduled email is due.</summary>
    private void Check()
    {
        lock (_checkLock)
        {
            try
            {
                var cfg = Plugin.Instance?.Configuration;
                if (cfg is null)
                {
                    return;
                }

                var utcNow = DateTime.UtcNow;
                var localNow = DateTime.Now;
                var due = Schedule.LatestDue(localNow, cfg)?.ToUniversalTime();
                var key = Schedule.Key(cfg);
                var start = false;

                SendState.Update(st =>
                {
                    if (st.ScheduleKey != key)
                    {
                        // First start, or the schedule was changed in the settings: a time that has already
                        // passed under this schedule counts as handled, so saving the settings never sends
                        // emails straight away.
                        st.ScheduleKey = key;
                        st.LastDueUtc = due;
                        st.PendingDueUtc = null;
                        return;
                    }

                    if (!IsDue(cfg, st, utcNow, localNow))
                    {
                        return;
                    }

                    if (st.PendingDueUtc == due && st.LastAttemptUtc is { } tried && utcNow - tried < RetryAfter)
                    {
                        return; // started recently: still running, or failed and waiting to retry
                    }

                    if (st.PendingDueUtc != due)
                    {
                        st.PendingDueUtc = due;
                        st.DoneFor = [];
                        st.DoneChannels = [];
                        st.PartlySentUtc = null;
                        st.Attempts = 0;
                    }

                    st.Attempts++;
                    st.LastAttemptUtc = utcNow;
                    start = true;
                });

                if (start)
                {
                    if (utcNow - due!.Value > Late)
                    {
                        _logger.LogInformation("What's Next: sending the emails due at {Due}, missed while the server was off", due.Value.ToLocalTime());
                    }
                    else
                    {
                        _logger.LogInformation("What's Next: sending the emails due at {Due}", due.Value.ToLocalTime());
                    }

                    _tasks.QueueScheduledTask<SendWhatsNextTask>();
                }
            }
            catch (Exception e)
            {
                _logger.LogWarning(e, "What's Next: schedule check failed");
            }
        }
    }

    /// <summary>
    /// Earlier versions used a weekly trigger on the task. Sending is now driven from here, so a trigger
    /// would send twice: remove it.
    /// </summary>
    private void RemoveTaskTriggers()
    {
        try
        {
            var worker = _tasks.ScheduledTasks.FirstOrDefault(w => w.ScheduledTask is SendWhatsNextTask);
            if (worker is { Triggers.Count: > 0 })
            {
                worker.Triggers = [];
                _logger.LogInformation("What's Next: removed the old trigger of the send task");
            }
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "What's Next: could not update the send task");
        }
    }
}
