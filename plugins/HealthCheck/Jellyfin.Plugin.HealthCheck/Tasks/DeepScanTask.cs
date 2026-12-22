using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Scanning;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.HealthCheck.Tasks;

/// <summary>The deep scan: on demand (no schedule by default), because it decodes whole files.</summary>
public class DeepScanTask : IScheduledTask, IConfigurableScheduledTask
{
    private readonly ScanCoordinator _scans;

    /// <summary>Initializes a new instance of the <see cref="DeepScanTask"/> class.</summary>
    /// <param name="scans">Scan coordinator.</param>
    public DeepScanTask(ScanCoordinator scans)
    {
        _scans = scans;
    }

    /// <inheritdoc />
    public string Name => "Health Check: deep scan";

    /// <inheritdoc />
    public string Key => "HealthCheckDeep";

    /// <inheritdoc />
    public string Description => "Decodes whole files with ffmpeg to find damage in the middle of a file. Slow: by default only new or changed files, within the limits set in the plugin settings.";

    /// <inheritdoc />
    public string Category => "Health Check";

    /// <inheritdoc />
    public bool IsHidden => false;

    /// <inheritdoc />
    public bool IsEnabled => true;

    /// <inheritdoc />
    public bool IsLogged => true;

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken) => _scans.RunDeepAsync(progress, cancellationToken);

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => Array.Empty<TaskTriggerInfo>();
}
