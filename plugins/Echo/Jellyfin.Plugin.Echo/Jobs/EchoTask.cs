using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.Echo.Jobs;

/// <summary>The scheduled task: looks for titles without subtitles and puts them in the queue for the night.</summary>
public sealed class EchoTask : IScheduledTask
{
    private readonly EchoWorker _worker;

    /// <summary>Initializes a new instance of the <see cref="EchoTask"/> class.</summary>
    /// <param name="worker">The worker.</param>
    public EchoTask(EchoWorker worker) => _worker = worker;

    /// <inheritdoc />
    public string Name => "Echo: subtitles for titles without them";

    /// <inheritdoc />
    public string Key => "EchoScan";

    /// <inheritdoc />
    public string Description => "Finds films and episodes without subtitles in the chosen languages and queues them; Echo works on them in the allowed hours.";

    /// <inheritdoc />
    public string Category => "Echo";

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        if (Plugin.Instance?.Configuration.Automatic != false)
        {
            _worker.Scan();
        }

        progress.Report(100);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        var hour = Plugin.Instance?.Configuration.FromHour ?? 1;
        yield return new TaskTriggerInfo { Type = TaskTriggerInfoType.DailyTrigger, TimeOfDayTicks = TimeSpan.FromHours(hour).Ticks };
    }
}
