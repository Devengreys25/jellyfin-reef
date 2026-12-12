using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WhatsNext.Configuration;
using Jellyfin.Plugin.WhatsNext.Newsletter;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WhatsNext;

/// <summary>
/// Scheduled task: sends the email to every enabled recipient.
/// Day, time and frequency are chosen in the plugin settings (see <see cref="ScheduleSync"/>).
/// </summary>
public class SendWhatsNextTask : IScheduledTask
{
    private readonly NewsletterService _service;
    private readonly IUserManager _users;
    private readonly ILogger<SendWhatsNextTask> _logger;

    public SendWhatsNextTask(NewsletterService service, IUserManager users, ILogger<SendWhatsNextTask> logger)
    {
        _service = service;
        _users = users;
        _logger = logger;
    }

    private static Texts T => Texts.For(Plugin.Instance?.Configuration.EmailLanguage);

    public string Name => T.TaskName;

    public string Key => "WhatsNextSend";

    public string Description => T.TaskDescription;

    public string Category => "What's Next";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var cfg = Plugin.Instance?.Configuration;
        if (cfg is null)
        {
            return;
        }

        // The task runs every week on the chosen day; with "twice a month" or "once a month" the
        // other weeks are skipped. Starting it by hand at any other time sends right away.
        var localNow = DateTime.Now;
        var looksScheduled = localNow.DayOfWeek == cfg.SendDay && Math.Abs(localNow.Hour - Schedule.Hour(cfg)) <= 1;
        if (looksScheduled && !Schedule.IsSendDay(localNow, cfg))
        {
            _logger.LogInformation(
                "What's Next: nothing due today ({Frequency}); next send {Next}",
                cfg.Frequency,
                Schedule.NextSend(localNow, cfg));
            return;
        }

        var recipients = cfg.Recipients
            .Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Email) && Guid.TryParse(r.UserId, out _))
            .ToList();
        if (recipients.Count == 0)
        {
            _logger.LogInformation("What's Next: no enabled recipients, nothing to send");
            return;
        }

        var errors = 0;
        for (var i = 0; i < recipients.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var r = recipients[i];
            var user = _users.GetUserById(Guid.Parse(r.UserId));
            if (user is null)
            {
                _logger.LogWarning("What's Next: user {UserId} not found", r.UserId);
                continue;
            }

            try
            {
                await _service.SendAsync(user, r.Email, cfg, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                errors++;
                _logger.LogError(e, "What's Next: sending to {Email} failed", r.Email);
            }

            progress.Report(100.0 * (i + 1) / recipients.Count);
        }

        if (errors == recipients.Count)
        {
            throw new InvalidOperationException(Texts.For(cfg.EmailLanguage).ErrNothingSent);
        }
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        return [TriggerFor(Plugin.Instance?.Configuration ?? new PluginConfiguration())];
    }

    /// <summary>The weekly trigger matching the settings (day and time).</summary>
    internal static TaskTriggerInfo TriggerFor(PluginConfiguration cfg) => new()
    {
        Type = TaskTriggerInfoType.WeeklyTrigger,
        DayOfWeek = cfg.SendDay,
        TimeOfDayTicks = TimeSpan.FromHours(Schedule.Hour(cfg)).Ticks,
    };
}
