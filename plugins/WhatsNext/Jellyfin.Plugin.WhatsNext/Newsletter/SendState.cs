using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>
/// What the scheduler remembers between restarts (state.json in the plugin's data folder).
/// </summary>
public sealed class SendState
{
    private static readonly object Lock = new();

    /// <summary>Gets or sets the scheduled time (UTC) that was last handled: sent, or skipped on purpose.</summary>
    public DateTime? LastDueUtc { get; set; }

    /// <summary>Gets or sets when the emails were last sent on schedule (UTC). The next email covers the time since.</summary>
    public DateTime? LastSentUtc { get; set; }

    /// <summary>Gets or sets the scheduled time (UTC) of a send that was started but has not succeeded yet.</summary>
    public DateTime? PendingDueUtc { get; set; }

    /// <summary>Gets or sets when a scheduled send was last started (UTC), to wait before retrying a failed one.</summary>
    public DateTime? LastAttemptUtc { get; set; }

    /// <summary>Gets or sets who already got the emails of <see cref="PendingDueUtc"/>, so a retry leaves them alone.</summary>
    public List<string> DoneFor { get; set; } = [];

    /// <summary>
    /// Gets or sets the channels that worked for who isn't in <see cref="DoneFor"/> yet, because another one of theirs
    /// didn't ("user id|Email"): a retry leaves those alone.
    /// </summary>
    public List<string> DoneChannels { get; set; } = [];

    /// <summary>Gets or sets when the first try that reached only some channels started (UTC): a retry suggests its titles again.</summary>
    public DateTime? PartlySentUtc { get; set; }

    /// <summary>Gets or sets how many times the send of <see cref="PendingDueUtc"/> was started.</summary>
    public int Attempts { get; set; }

    /// <summary>Gets or sets the schedule (frequency, day, hour) the state refers to.</summary>
    public string? ScheduleKey { get; set; }

    public static SendState Load()
    {
        lock (Lock)
        {
            return Read();
        }
    }

    /// <summary>Reads, changes and writes the state in one step.</summary>
    public static SendState Update(Action<SendState> change)
    {
        lock (Lock)
        {
            var state = Read();
            change(state);
            try
            {
                Storage.Write("state.json", JsonSerializer.Serialize(state));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Next check tries again.
            }

            return state;
        }
    }

    private static SendState Read()
    {
        try
        {
            var path = Storage.File("state.json");
            if (File.Exists(path))
            {
                return JsonSerializer.Deserialize<SendState>(File.ReadAllText(path)) ?? new SendState();
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
        }

        return new SendState();
    }
}
