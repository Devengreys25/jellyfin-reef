using System;
using System.Collections.Generic;
using System.Globalization;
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

    /// <summary>After this many tries, an hour apart, who still can't be reached waits for the next email.</summary>
    private const int MostAttempts = 6;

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
        var started = DateTime.UtcNow;
        var state = SendState.Load();
        var pendingDue = state.PendingDueUtc;
        var done = pendingDue is null ? [] : state.DoneFor.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var channels = pendingDue is null ? [] : state.DoneChannels.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var recipients = cfg.Recipients
            .Where(r => r.Enabled && NewsletterService.HasChannel(r, cfg) && Guid.TryParse(r.UserId, out _))
            .ToList();
        if (recipients.Count == 0)
        {
            _logger.LogInformation("What's Next: no enabled recipients, nothing to send");
            MarkSent(pendingDue);
            return;
        }

        var failed = new List<string>();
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

            if (done.Contains(r.UserId))
            {
                continue; // got it on an earlier try
            }

            try
            {
                var already = channels.Where(x => x.StartsWith(r.UserId + "|", StringComparison.OrdinalIgnoreCase)).Select(x => x[(r.UserId.Length + 1)..]).ToHashSet(StringComparer.Ordinal);
                var result = await _service.SendAsync(user, r, cfg, cancellationToken, already: already, since: state.PartlySentUtc).ConfigureAwait(false);
                if (pendingDue is null || result.Failed.Count == 0)
                {
                    done.Add(r.UserId);
                }
                else
                {
                    // Some channels got it: only the others are tried again.
                    channels.UnionWith(result.Sent.Select(c => r.UserId + "|" + c));
                    failed.Add(user.Username + " (" + string.Join(", ", result.Failed.Select(f => f.Split(':')[0])) + ")");
                }

                if (pendingDue is not null)
                {
                    SendState.Update(st =>
                    {
                        if (st.PendingDueUtc != pendingDue)
                        {
                            return;
                        }

                        if (done.Contains(r.UserId) && !st.DoneFor.Contains(r.UserId))
                        {
                            st.DoneFor.Add(r.UserId);
                        }

                        st.DoneChannels = channels.ToList();
                        if (channels.Count > 0)
                        {
                            st.PartlySentUtc ??= started;
                        }
                    });
                }
            }
            catch (Exception e) when (!cancellationToken.IsCancellationRequested)
            {
                failed.Add(user.Username);
                _logger.LogError(e, "What's Next: sending to {User} failed", user.Username);
            }

            progress.Report(100.0 * (i + 1) / recipients.Count);
        }

        if (failed.Count > 0 && done.Count == 0 && channels.Count == 0)
        {
            // Nothing went out: the scheduler tries again in an hour.
            throw new InvalidOperationException(Texts.For(cfg.EmailLanguage).ErrNothingSent);
        }

        if (failed.Count > 0 && pendingDue is not null)
        {
            if (state.Attempts < MostAttempts)
            {
                // Someone got nothing, or not on every channel: the scheduler tries again in an hour, only for what is missing.
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, Texts.For(cfg.EmailLanguage).ErrSomeNotSent, string.Join(", ", failed)));
            }

            _logger.LogWarning("What's Next: giving up on {Users} until the next email, after {Count} tries", string.Join(", ", failed), state.Attempts);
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
            if (st.PendingDueUtc != due)
            {
                return; // another one came due while this was going out
            }

            st.PendingDueUtc = null;
            st.DoneFor = [];
            st.DoneChannels = [];
            st.PartlySentUtc = null;
            st.Attempts = 0;
        });
    }

    /// <summary>No trigger: <see cref="SendScheduler"/> starts the task.</summary>
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => [];
}
