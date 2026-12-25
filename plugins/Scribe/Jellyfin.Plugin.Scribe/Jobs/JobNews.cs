using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Configuration;
using Jellyfin.Plugin.Scribe.Text;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;
using Reef.Shared;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>
/// Says when subtitles are ready, or couldn't be made: a film can take hours. One message for each title; the episodes of
/// a series asked together get one when the last is done. What couldn't be sent is tried again.
/// </summary>
public sealed class JobNews
{
    private static readonly TimeSpan[] Again = [TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1)];

    // The reasons Scribe gives, in Italian; the rest is shown as it is.
    private static readonly (string En, string It)[] Reasons =
    [
        ("The model is not downloaded yet", "il modello non è ancora scaricato: premi «Installa» nelle impostazioni di Scribe"),
        ("whisper.cpp is not installed yet", "il motore non è ancora installato: premi «Installa» nelle impostazioni di Scribe"),
        ("whisper-cli not found", "whisper-cli non si trova: controlla il percorso nelle impostazioni di Scribe"),
        ("No ready-made whisper.cpp for this system", "non c'è un motore pronto per questo sistema: installa whisper.cpp tu, o usa un server"),
        ("whisper.cpp failed", "il motore si è fermato con un errore: i dettagli sono nella cronologia di Scribe"),
        ("No speech found in the audio", "nell'audio non è stato trovato parlato"),
        ("No audio in the file", "il file non ha audio"),
        ("The video file can't be read", "il file video non si riesce a leggere"),
        ("ffmpeg could not read the audio", "ffmpeg non è riuscito a leggere l'audio"),
        ("Jellyfin can't write in", "Jellyfin non ha il permesso di scrivere accanto al film né nella cartella dei metadati"),
    ];

    private readonly IHttpClientFactory _http;
    private readonly ScribeStore _store;
    private readonly ILibraryManager _library;
    private readonly ILogger<JobNews> _logger;
    private readonly SemaphoreSlim _one = new(1, 1);
    private int _tries;
    private bool _later;

    /// <summary>Initializes a new instance of the <see cref="JobNews"/> class.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="store">The history.</param>
    /// <param name="library">Library.</param>
    /// <param name="logger">Logger.</param>
    public JobNews(IHttpClientFactory http, ScribeStore store, ILibraryManager library, ILogger<JobNews> logger)
    {
        _http = http;
        _store = store;
        _library = library;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>The channels filled in.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>The channels.</returns>
    public static List<Channel> Channels(PluginConfiguration c) => Channel.From(c.TelegramBotToken, c.TelegramChatId, c.DiscordWebhook, c.NtfyServer, c.NtfyTopic, c.NtfyToken);

    /// <summary>Marks a finished job as something to tell, before it goes in the history.</summary>
    /// <param name="entry">The job.</param>
    public static void Mark(HistoryEntry entry)
    {
        // Stopped by someone: they know.
        var c = Config;
        if (entry.Message is "stopped" or "cancelled" || !(entry.Ok ? c.NotifyDone : c.NotifyFailed))
        {
            return;
        }

        entry.ToTell = Channels(c).Select(x => x.Name).ToList();
    }

    /// <summary>Tells what is finished, leaving out the series with episodes still in the queue.</summary>
    /// <param name="waiting">Gives the titles still to do.</param>
    /// <param name="again">Another try of what couldn't be sent.</param>
    /// <returns>A task.</returns>
    public async Task TellAsync(Func<IReadOnlyCollection<Guid>> waiting, bool again = false)
    {
        await _one.WaitAsync().ConfigureAwait(false);
        try
        {
            // A new job starts the tries again.
            _tries = again ? _tries : 0;
            _later &= !again;
            var c = Config;
            var recent = DateTime.UtcNow.AddDays(-7);
            var busy = waiting().Select(Series).Where(s => s is not null).Select(s => s!.Id).ToHashSet();
            var ready = _store.History().Where(h => h.ToTell.Count > 0 && h.At > recent && !(Series(h) is { } s && busy.Contains(s.Id))).OrderBy(h => h.At).ToList();
            var failed = false;
            foreach (var channel in Channels(c))
            {
                var mine = ready.Where(h => h.ToTell.Contains(channel.Name)).ToList();
                if (mine.Count == 0)
                {
                    continue;
                }

                var (title, text) = Message(mine, c);
                if (await channel.TryAsync(_http, title, text).ConfigureAwait(false) is { } problem)
                {
                    failed = true;
                    _logger.LogWarning("Scribe: notification not sent: {Reason}", problem);
                }
                else
                {
                    _store.Told(mine.Select(h => h.Id), channel.Name);
                }
            }

            if (failed && !_later && _tries < Again.Length)
            {
                _later = true;
                _ = Task.Delay(Again[_tries++]).ContinueWith(_ => TellAsync(waiting, true), TaskScheduler.Default);
            }
        }
        catch (Exception e)
        {
            _logger.LogWarning("Scribe: notification not sent: {Message}", e.Message);
        }
        finally
        {
            _one.Release();
        }
    }

    /// <summary>Sends a test message.</summary>
    /// <param name="c">The channels, as they are on the page now.</param>
    /// <returns>What went wrong, or null when no channel is filled in.</returns>
    public async Task<List<string>?> TestAsync(PluginConfiguration c)
    {
        var channels = Channels(c);
        if (channels.Count == 0)
        {
            return null;
        }

        var failed = new List<string>();
        foreach (var channel in channels)
        {
            if (await channel.TryAsync(_http, "Scribe", Italian(c) ? "Messaggio di prova: le notifiche di Scribe arrivano qui." : "Test message: Scribe's notifications arrive here.").ConfigureAwait(false) is { } problem)
            {
                failed.Add(problem);
            }
        }

        return failed;
    }

    private Series? Series(HistoryEntry h) => Guid.TryParse(h.ItemId, out var id) ? Series(id) : null;

    private Series? Series(Guid id) => _library.GetItemById(id) is Episode e ? e.Series : null;

    private static bool Italian(PluginConfiguration c) => c.Language == "it" || (c.Language != "en" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "it");

    private (string Title, string Text) Message(List<HistoryEntry> jobs, PluginConfiguration c)
    {
        var it = Italian(c);
        var title = jobs.All(h => h.Ok && h.Languages.Count + h.Styled.Count > 0) ? (it ? "Scribe: sottotitoli pronti" : "Scribe: subtitles ready")
            : jobs.All(h => !h.Ok) ? (it ? "Scribe: sottotitoli non riusciti" : "Scribe: subtitles not made")
            : (it ? "Scribe: lavori finiti" : "Scribe: jobs finished");
        var lines = new List<string>();
        foreach (var group in jobs.GroupBy(h => Series(h)?.Id ?? Guid.Empty))
        {
            // A line for each film; the episodes of a series that ended the same way are on one line.
            var series = group.Key == Guid.Empty ? null : Series(group.First());
            foreach (var same in series is null ? group.Select(h => new[] { h }) : group.GroupBy(h => Outcome(h, it)).Select(g => g.ToArray()))
            {
                var episodes = same.Select(h => h.ItemId).Distinct().Count();
                var name = episodes == 1 ? same[0].Name : series!.Name + ", " + episodes + (it ? " episodi" : " episodes");
                lines.Add("• " + name + ": " + Outcome(same[0], it) + (same[0].Languages.Count > 0 ? Took(same.Sum(h => h.Seconds)) : string.Empty));
            }
        }

        return (title, string.Join('\n', lines));
    }

    private static string Outcome(HistoryEntry h, bool it)
    {
        var parts = new List<string>();
        if (h.Languages.Count > 0)
        {
            parts.Add(Names(h.Languages, it));
        }
        else if (h.Styled.Count > 0)
        {
            parts.Add((it ? "copia con lo stile scelto, " : "copy in the chosen look, ") + Names(h.Styled, it));
        }

        var why = Why(h.Message, it);
        if (h.NotFound.Count > 0)
        {
            why = Names(h.NotFound, it) + ": " + why;
        }
        else if (!h.Ok)
        {
            why = (it ? "non riusciti" : "not made") + (why.Length > 0 ? ", " + why : string.Empty);
        }

        if (why.Length > 0)
        {
            parts.Add(why);
        }

        return parts.Count > 0 ? string.Join("; ", parts) : it ? "niente di nuovo" : "nothing new";
    }

    // "nothing_missing", "fr: no_translator; de: no_translator", or the words of what went wrong.
    private static string Why(string message, bool it)
    {
        var parts = message.Split("; ", StringSplitOptions.RemoveEmptyEntries).Select(m =>
        {
            var at = m.IndexOf(": ", StringComparison.Ordinal);
            var language = at > 0 ? Languages.Find(m[..at]) : null;
            var said = Code(language is null ? m : m[(at + 2)..], it);
            return language is null ? said : (it ? language.NameIt.ToLowerInvariant() : language.NameEn) + ": " + said;
        });
        return string.Join("; ", parts);
    }

    private static string Code(string m, bool it)
    {
        if (m.StartsWith("audio_is:", StringComparison.Ordinal))
        {
            var l = Languages.Find(m[9..]);
            return it ? "l'audio è in " + (l?.NameIt.ToLowerInvariant() ?? m[9..]) + ", non tra le lingue scelte" : "the audio is in " + (l?.NameEn ?? m[9..]) + ", not among the chosen languages";
        }

        if (m.StartsWith("no_space:", StringComparison.Ordinal) && m.Split(':') is { Length: 3 } room)
        {
            return it ? $"spazio insufficiente sul disco: servono {room[1]} MB, liberi {room[2]} MB" : $"not enough room on the disk: {room[1]} MB needed, {room[2]} MB free";
        }

        switch (m)
        {
            case "nothing_missing":
                return it ? "non mancava niente" : "nothing was missing";
            case "no_translator":
                return it ? "nessun traduttore impostato" : "no translator set";
            case "not_found_online":
                return it ? "non trovati su internet" : "not found online";
        }

        if (it && Reasons.FirstOrDefault(r => m.StartsWith(r.En, StringComparison.Ordinal)) is { It: not null } known)
        {
            return known.It;
        }

        return m.Length > 160 ? m[..160] + "…" : m;
    }

    private static string Names(IEnumerable<string> codes, bool it) =>
        string.Join(", ", codes.Select(c => Languages.Find(c) is { } l ? (it ? l.NameIt.ToLowerInvariant() : l.NameEn) : c));

    private static string Took(double seconds)
    {
        var minutes = (int)Math.Round(seconds / 60);
        return minutes < 1 ? string.Empty : ", in " + (minutes < 60 ? minutes + " min" : (minutes / 60) + " h " + (minutes % 60) + " min");
    }
}
