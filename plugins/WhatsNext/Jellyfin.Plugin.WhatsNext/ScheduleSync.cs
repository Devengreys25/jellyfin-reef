using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WhatsNext.Newsletter;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WhatsNext;

/// <summary>
/// Keeps the scheduled task in line with the day and time chosen in the plugin settings:
/// when Jellyfin starts and every time the settings are saved.
/// </summary>
public sealed class ScheduleSync : IHostedService, IDisposable
{
    private readonly ITaskManager _tasks;
    private readonly ILogger<ScheduleSync> _logger;
    private readonly CancellationTokenSource _stop = new();

    public ScheduleSync(ITaskManager tasks, ILogger<ScheduleSync> logger)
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

        // At startup the scheduled tasks may not be registered yet: keep trying for a few minutes.
        _ = Task.Run(
            async () =>
            {
                try
                {
                    for (var i = 0; i < 30; i++)
                    {
                        if (Apply())
                        {
                            return;
                        }

                        await Task.Delay(TimeSpan.FromSeconds(10), _stop.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                }
            },
            CancellationToken.None);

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

    public void Dispose() => _stop.Dispose();

    private void OnConfigurationChanged(object? sender, BasePluginConfiguration e) => Apply();

    /// <summary>Sets the weekly trigger to the chosen day and time. False if the task isn't there yet.</summary>
    private bool Apply()
    {
        try
        {
            var cfg = Plugin.Instance?.Configuration;
            var worker = _tasks.ScheduledTasks.FirstOrDefault(w => w.ScheduledTask is SendWhatsNextTask);
            if (cfg is null || worker is null)
            {
                return false;
            }

            var wanted = SendWhatsNextTask.TriggerFor(cfg);
            var current = worker.Triggers;
            if (current.Count == 1
                && current[0].Type == wanted.Type
                && current[0].DayOfWeek == wanted.DayOfWeek
                && current[0].TimeOfDayTicks == wanted.TimeOfDayTicks)
            {
                return true;
            }

            worker.Triggers = [wanted];
            _logger.LogInformation(
                "What's Next: scheduled {Frequency}, {Day} at {Hour}:00",
                cfg.Frequency,
                cfg.SendDay,
                Schedule.Hour(cfg));
            return true;
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "What's Next: could not update the schedule");
            return true;
        }
    }
}
