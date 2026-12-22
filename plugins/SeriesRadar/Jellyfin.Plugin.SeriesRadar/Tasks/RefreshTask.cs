using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SeriesRadar.Radar;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.SeriesRadar.Tasks;

/// <summary>The scheduled update: links new series to TVmaze and checks episodes and seasons.</summary>
public class RefreshTask : IScheduledTask, IConfigurableScheduledTask
{
    private readonly RadarService _radar;

    /// <summary>Initializes a new instance of the <see cref="RefreshTask"/> class.</summary>
    /// <param name="radar">The radar.</param>
    public RefreshTask(RadarService radar)
    {
        _radar = radar;
    }

    /// <inheritdoc />
    public string Name => "Series Radar: update";

    /// <inheritdoc />
    public string Key => "SeriesRadarRefresh";

    /// <inheritdoc />
    public string Description => "Checks your series against TVmaze: missing and new episodes, upcoming seasons, ended series.";

    /// <inheritdoc />
    public string Category => "Series Radar";

    /// <inheritdoc />
    public bool IsHidden => false;

    /// <inheritdoc />
    public bool IsEnabled => true;

    /// <inheritdoc />
    public bool IsLogged => true;

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        if (_radar.SkipScheduled())
        {
            progress.Report(100);
            return Task.CompletedTask;
        }

        return _radar.RunAsync(progress, cancellationToken);
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        return new[] { new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(6).Ticks } };
    }
}
