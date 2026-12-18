using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WhatsNext.Newsletter;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WhatsNext;

/// <summary>
/// The "send" task: emails every enabled recipient. It has no trigger of its own: <see cref="SendScheduler"/>
/// starts it on the schedule chosen in the settings (and catches up on missed sends). Started by hand
/// from Scheduled Tasks, it sends right away and leaves the schedule as it is.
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

        // Set by the scheduler when it starts a scheduled send; null when the task is started by hand.
        var pendingDue = SendState.Load().PendingDueUtc;

        var recipients = cfg.Recipients
            .Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Email) && Guid.TryParse(r.UserId, out _))
            .ToList();
        if (recipients.Count == 0)
        {
            _logger.LogInformation("What's Next: no enabled recipients, nothing to send");
            MarkSent(pendingDue);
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
            // Nothing went out: the scheduler tries again in an hour.
            throw new InvalidOperationException(Texts.For(cfg.EmailLanguage).ErrNothingSent);
        }

        MarkSent(pendingDue);
    }

    /// <summary>Records a scheduled send as done, so the next email covers the time from now.</summary>
    private static void MarkSent(DateTime? due)
    {
        if (due is null)
        {
            return;
        }

        SendState.Update(st =>
        {
            if (st.LastDueUtc is null || due > st.LastDueUtc)
            {
                st.LastDueUtc = due;
            }

            st.LastSentUtc = DateTime.UtcNow;
            st.PendingDueUtc = null;
        });
    }

    /// <summary>No trigger: <see cref="SendScheduler"/> starts the task.</summary>
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => [];
}
