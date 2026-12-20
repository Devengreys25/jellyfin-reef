using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Configuration;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HealthCheck.Tasks;

/// <summary>
/// Writes the quick scan's frequency from the settings into Jellyfin's scheduled tasks:
/// daily, weekly (Sunday), monthly (Sunday trigger, only the first Sunday runs) or never.
/// It only does so when the setting changes, so a trigger edited by hand in Scheduled tasks is kept.
/// </summary>
public class ScheduleService : IHostedService
{
    private readonly ITaskManager _tasks;
    private readonly ILogger<ScheduleService> _logger;
    private int _applying;

    /// <summary>Initializes a new instance of the <see cref="ScheduleService"/> class.</summary>
    /// <param name="tasks">Scheduled tasks.</param>
    /// <param name="logger">Logger.</param>
    public ScheduleService(ITaskManager tasks, ILogger<ScheduleService> logger)
    {
        _tasks = tasks;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Plugin.Instance is not null)
        {
            Plugin.Instance.ConfigurationChanged += OnConfigurationChanged;
        }

        // The scheduled tasks may not be loaded yet when the server starts: try again a bit later.
        _ = Task.Run(async () =>
        {
            for (var i = 0; i < 12 && !Apply(); i++)
            {
                await Task.Delay(TimeSpan.FromSeconds(10), CancellationToken.None).ConfigureAwait(false);
            }
        }, CancellationToken.None);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (Plugin.Instance is not null)
        {
            Plugin.Instance.ConfigurationChanged -= OnConfigurationChanged;
        }

        return Task.CompletedTask;
    }

    private void OnConfigurationChanged(object? sender, BasePluginConfiguration e) => Apply();

    // Returns false when the task isn't there yet.
    private bool Apply()
    {
        var plugin = Plugin.Instance;
        if (plugin is null)
        {
            return true;
        }

        var config = plugin.Configuration;
        var frequency = (config.QuickFrequency ?? "daily").ToLowerInvariant();
        var hour = Math.Clamp(config.QuickHour, 0, 23);
        var wanted = frequency + "@" + hour.ToString(CultureInfo.InvariantCulture);
        if (string.Equals(config.AppliedSchedule, wanted, StringComparison.Ordinal))
        {
            return true;
        }

        if (Interlocked.Exchange(ref _applying, 1) == 1)
        {
            return true;
        }

        try
        {
            var worker = _tasks.ScheduledTasks.FirstOrDefault(w => w.ScheduledTask.Key == "HealthCheckQuick");
            if (worker is null)
            {
                return false;
            }

            var at = TimeSpan.FromHours(hour).Ticks;
            worker.Triggers = frequency switch
            {
                "never" => Array.Empty<TaskTriggerInfo>(),
                "weekly" or "monthly" => new[] { new TaskTriggerInfo { Type = TaskTriggerInfoType.WeeklyTrigger, DayOfWeek = DayOfWeek.Sunday, TimeOfDayTicks = at } },
                _ => new[] { new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = at } }
            };
            config.AppliedSchedule = wanted;
            plugin.SaveConfiguration();
            _logger.LogInformation("Health Check: quick scan scheduled {Schedule}", wanted);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health Check: could not set the quick scan schedule");
            return true;
        }
        finally
        {
            Interlocked.Exchange(ref _applying, 0);
        }
    }
}
