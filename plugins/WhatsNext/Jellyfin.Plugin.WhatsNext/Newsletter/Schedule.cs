using System;
using Jellyfin.Plugin.WhatsNext.Configuration;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>
/// The send calendar: on which days the email goes out and where its period starts.
/// All dates are in the server's local time.
/// </summary>
public static class Schedule
{
    /// <summary>True when an email is due on this date.</summary>
    public static bool IsSendDay(DateTime localDate, PluginConfiguration cfg)
    {
        if (localDate.DayOfWeek != cfg.SendDay)
        {
            return false;
        }

        var day = localDate.Day;
        return cfg.Frequency switch
        {
            SendFrequency.Monthly => day <= 7,
            SendFrequency.TwiceMonthly => day <= 7 || (day >= 15 && day <= 21),
            _ => true,
        };
    }

    /// <summary>Date and time of the send before <paramref name="localNow"/> (not counting that day).</summary>
    public static DateTime PreviousSend(DateTime localNow, PluginConfiguration cfg)
    {
        var d = localNow.Date.AddDays(-1);
        for (var i = 0; i < 62 && !IsSendDay(d, cfg); i++)
        {
            d = d.AddDays(-1);
        }

        return d.AddHours(Hour(cfg));
    }

    /// <summary>Date and time of the next send after <paramref name="localNow"/>.</summary>
    public static DateTime NextSend(DateTime localNow, PluginConfiguration cfg)
    {
        var d = localNow.Date;
        for (var i = 0; i < 62; i++)
        {
            var at = d.AddHours(Hour(cfg));
            if (at > localNow && IsSendDay(d, cfg))
            {
                return at;
            }

            d = d.AddDays(1);
        }

        return d.AddHours(Hour(cfg));
    }

    /// <summary>
    /// The most recent scheduled time at or before <paramref name="localNow"/>, or null if there is none
    /// in the last two months.
    /// </summary>
    public static DateTime? LatestDue(DateTime localNow, PluginConfiguration cfg)
    {
        var d = localNow.Date;
        for (var i = 0; i < 62; i++)
        {
            if (IsSendDay(d, cfg))
            {
                var at = d.AddHours(Hour(cfg));
                if (at <= localNow)
                {
                    return at;
                }
            }

            d = d.AddDays(-1);
        }

        return null;
    }

    /// <summary>Identifies the schedule, to notice when it is changed in the settings.</summary>
    public static string Key(PluginConfiguration cfg) => $"{cfg.Frequency}|{cfg.SendDay}|{Hour(cfg)}";

    /// <summary>
    /// Start (UTC) of the period the email covers: the last scheduled send (which may have been late,
    /// if the server was off), or the previous scheduled time when there is no record of one.
    /// </summary>
    public static DateTime HistoryStartUtc(DateTime utcNow, PluginConfiguration cfg)
    {
        if (!cfg.AutoHistory)
        {
            return utcNow.AddDays(-Math.Max(1, cfg.DaysBack));
        }

        return LastEmailUtc(utcNow, cfg);
    }

    /// <summary>When (UTC) the email before this one went out, or was due when there is no record of one.</summary>
    /// <param name="utcNow">Now.</param>
    /// <param name="cfg">Settings.</param>
    /// <returns>The time.</returns>
    public static DateTime LastEmailUtc(DateTime utcNow, PluginConfiguration cfg)
    {
        if (SendState.Load().LastSentUtc is { } last && last < utcNow && last > utcNow.AddDays(-62))
        {
            return last;
        }

        return PreviousSend(utcNow.ToLocalTime(), cfg).ToUniversalTime();
    }

    internal static int Hour(PluginConfiguration cfg) => Math.Clamp(cfg.SendHour, 0, 23);
}
