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

    /// <summary>Start (UTC) of the period the email covers.</summary>
    public static DateTime HistoryStartUtc(DateTime utcNow, PluginConfiguration cfg)
    {
        if (!cfg.AutoHistory)
        {
            return utcNow.AddDays(-Math.Max(1, cfg.DaysBack));
        }

        return PreviousSend(utcNow.ToLocalTime(), cfg).ToUniversalTime();
    }

    internal static int Hour(PluginConfiguration cfg) => Math.Clamp(cfg.SendHour, 0, 23);
}
