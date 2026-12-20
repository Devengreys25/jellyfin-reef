using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Scanning;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.HealthCheck.Tasks;

/// <summary>The quick scan, every night at 3:00 by default.</summary>
public class QuickScanTask : IScheduledTask, IConfigurableScheduledTask
{
    private readonly ScanCoordinator _scans;

    /// <summary>Initializes a new instance of the <see cref="QuickScanTask"/> class.</summary>
    /// <param name="scans">Scan coordinator.</param>
    public QuickScanTask(ScanCoordinator scans)
    {
        _scans = scans;
    }

    /// <inheritdoc />
    public string Name => "Health Check: quick scan";

    /// <inheritdoc />
    public string Key => "HealthCheckQuick";

    /// <inheritdoc />
    public string Description => "Checks every video file with the information Jellyfin already has, plus a light ffprobe on new or changed files: unreadable files, no audio, tracks without language, wrong length, broken external subtitles.";

    /// <inheritdoc />
    public string Category => "Health Check";

    /// <inheritdoc />
    public bool IsHidden => false;

    /// <inheritdoc />
    public bool IsEnabled => true;

    /// <inheritdoc />
    public bool IsLogged => true;

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        if (_scans.SkipScheduledQuick())
        {
            progress.Report(100);
            return Task.CompletedTask; // monthly: only the first Sunday of the month
        }

        return _scans.RunQuickAsync(progress, cancellationToken);
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        return new[]
        {
            new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(3).Ticks }
        };
    }
}
