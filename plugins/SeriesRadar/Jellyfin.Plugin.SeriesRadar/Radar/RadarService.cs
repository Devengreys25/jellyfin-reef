using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SeriesRadar.Configuration;
using Jellyfin.Plugin.SeriesRadar.Data;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SeriesRadar.Radar;

/// <summary>One episode in the season grid.</summary>
public sealed class GridEpisode
{
    /// <summary>Gets or sets the number.</summary>
    public int E { get; set; }

    /// <summary>Gets or sets have, missing, new, future or tba.</summary>
    public string S { get; set; } = string.Empty;

    /// <summary>Gets or sets the title.</summary>
    public string T { get; set; } = string.Empty;

    /// <summary>Gets or sets the air date (UTC).</summary>
    public DateTime? D { get; set; }

    /// <summary>Gets or sets the season it is in for Jellyfin, when that is another one.</summary>
    public int? YS { get; set; }

    /// <summary>Gets or sets the number it has in Jellyfin, when that is another one.</summary>
    public int? YE { get; set; }
}

/// <summary>One season in the grid.</summary>
public sealed class GridSeason
{
    /// <summary>Gets or sets the season number.</summary>
    public int N { get; set; }

    /// <summary>Gets or sets the premiere date.</summary>
    public DateTime? P { get; set; }

    /// <summary>Gets or sets the episodes.</summary>
    public List<GridEpisode> Eps { get; set; } = new();
}

/// <summary>An episode that matters: new, next, missing.</summary>
public sealed class EpisodeRef
{
    /// <summary>Gets or sets the season.</summary>
    public int Season { get; set; }

    /// <summary>Gets or sets the number.</summary>
    public int Number { get; set; }

    /// <summary>Gets or sets the title.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the air date (UTC).</summary>
    public DateTime? Airs { get; set; }
}

/// <summary>What the radar found for a series.</summary>
public sealed class Analysis
{
    /// <summary>Gets or sets the missing episodes as text ("S02: E06–E07 · S04: E01–E10").</summary>
    public string Missing { get; set; } = string.Empty;

    /// <summary>Gets or sets how many aired episodes are missing.</summary>
    public int MissingCount { get; set; }

    /// <summary>Gets or sets the episodes aired lately that you don't have.</summary>
    public List<EpisodeRef> New { get; set; } = new();

    /// <summary>Gets or sets the next episode to air, if known.</summary>
    public EpisodeRef? Next { get; set; }

    /// <summary>Gets or sets a new season announced (number), if any.</summary>
    public int? UpcomingSeason { get; set; }

    /// <summary>Gets or sets its premiere date, if known.</summary>
    public DateTime? UpcomingPremiere { get; set; }

    /// <summary>Gets or sets a value indicating whether the series has ended.</summary>
    public bool Ended { get; set; }

    /// <summary>Gets or sets how many episodes you have.</summary>
    public int Owned { get; set; }

    /// <summary>Gets or sets a value indicating whether your episodes are numbered straight through and were matched by their place.</summary>
    public bool Straight { get; set; }

    /// <summary>Gets or sets how many of your episodes TVmaze doesn't have, when so many that the missing ones can't be trusted.</summary>
    public int OddNumbers { get; set; }

    /// <summary>Gets or sets how many have aired.</summary>
    public int Aired { get; set; }

    /// <summary>Gets or sets the season grid.</summary>
    public List<GridSeason> Grid { get; set; } = new();

    /// <summary>Gets or sets what the notifications have already told, or null before the first update that looks.</summary>
    public ToldNews? Told { get; set; }

    /// <summary>Gets or sets the TVmaze data kept so the analysis can be redone without asking again.</summary>
    public TvShow? Show { get; set; }
}

/// <summary>What a running update is doing.</summary>
public sealed class RadarLive
{
    /// <summary>Gets or sets the series to go through.</summary>
    public int Total { get; set; }

    /// <summary>Gets or sets those done.</summary>
    public int Done { get; set; }

    /// <summary>Gets or sets the one being looked at.</summary>
    public string? Current { get; set; }
}

/// <summary>Matches the series to TVmaze, asks for their episodes and compares them with what you have.</summary>
public class RadarService
{
    /// <summary>The state of a series someone unlinked from TVmaze by hand.</summary>
    public const string Unlinked = "unlinked";

    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly RadarStore _store;
    private readonly TvMazeClient _tvmaze;
    private readonly SeriesReader _reader;
    private readonly ILogger<RadarService> _logger;
    private readonly RadarNews _news;
    private volatile RadarLive? _live;
    private volatile bool _manual;

    /// <summary>Initializes a new instance of the <see cref="RadarService"/> class.</summary>
    /// <param name="store">Database.</param>
    /// <param name="tvmaze">TVmaze client.</param>
    /// <param name="reader">Library reader.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="news">Notifications.</param>
    public RadarService(RadarStore store, TvMazeClient tvmaze, SeriesReader reader, ILogger<RadarService> logger, RadarNews news)
    {
        _news = news;
        _store = store;
        _tvmaze = tvmaze;
        _reader = reader;
        _logger = logger;
    }

    /// <summary>Gets what the running update is doing, or null.</summary>
    public RadarLive? Live => _live;

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>Marks the next update as started by hand (it always runs).</summary>
    public void MarkManual() => _manual = true;

    /// <summary>Whether a scheduled run now should be skipped (monthly: only the first Sunday).</summary>
    /// <returns>True to skip.</returns>
    public bool SkipScheduled()
    {
        var manual = _manual;
        _manual = false;
        var c = Config;
        if (manual || !string.Equals(c.Frequency, "monthly", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var now = DateTime.Now;
        return now.DayOfWeek == DayOfWeek.Sunday && now.Hour == Math.Clamp(c.Hour, 0, 23) && now.Minute < 45 && now.Day > 7;
    }

    /// <summary>Whether a series is followed, given the follow mode.</summary>
    /// <param name="s">The series.</param>
    /// <returns>True when followed.</returns>
    public static bool Followed(SeriesRecord s) =>
        s.Follow == 1 || (s.Follow is null && !string.Equals(Config.FollowMode, "chosen", StringComparison.OrdinalIgnoreCase));

    /// <summary>Reads the libraries again and adds or removes series (no TVmaze calls).</summary>
    public void Sync()
    {
        var excluded = Config.ExcludedLibraries ?? Array.Empty<string>();
        _store.Sync(_reader.Series(excluded), excluded);
    }

    /// <summary>The full update: every followed series.</summary>
    /// <param name="progress">Progress.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task.</returns>
    public async Task RunAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var live = new RadarLive();
        _live = live;
        _tvmaze.Unanswered = 0;
        var news = new List<NewsItem>();
        try
        {
            Sync();
            var all = _store.All();
            live.Total = all.Count;
            var config = Config;
            for (var i = 0; i < all.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Read again now: it may have been linked or left out from the page since the update started.
                var s = _store.Get(all[i].SeriesId);
                if (s is null)
                {
                    continue;
                }

                live.Current = s.Name;
                try
                {
                    if (s.Follow != 0)
                    {
                        await UpdateAsync(s, config, false, Followed(s), cancellationToken).ConfigureAwait(false);
                        if (Followed(s) && _store.Get(s.SeriesId) is { } done && string.IsNullOrEmpty(done.Error) && Read(done) is { } a)
                        {
                            var found = RadarNews.Changes(done.Name, done.Network, a, config);
                            var told = RadarNews.Snapshot(a);
                            if (!told.Same(a.Told))
                            {
                                a.Told = told;
                                done.Analysis = JsonSerializer.Serialize(a, Json);
                                _store.SaveResult(done);
                            }

                            news.AddRange(found);
                        }
                    }
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    // An answer that takes too long comes as a cancellation too: it costs this series its turn, not the others.
                    _logger.LogWarning("Series Radar: could not update {Name}: {Message}", s.Name, ex.Message);
                    s.Error = ex.Message;
                    _store.SaveResult(s);
                    if (_tvmaze.Unanswered >= 5)
                    {
                        throw new InvalidOperationException("TVmaze isn't answering: the update stops here and starts again next time.", ex);
                    }
                }

                live.Done = i + 1;
                progress.Report(100.0 * (i + 1) / Math.Max(1, all.Count));
            }

            _store.SetMeta("last_run", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        }
        finally
        {
            _live = null;
            _gate.Release();

            // Also when it stopped halfway: what it found is saved, and wouldn't be news the next time.
            await _news.SendAsync(news).ConfigureAwait(false);
        }
    }

    /// <summary>Updates one series now (from the page).</summary>
    /// <param name="id">Series id.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>busy, not_found, or null when done.</returns>
    public async Task<string?> UpdateOneAsync(string id, CancellationToken cancellationToken)
    {
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return "busy";
        }

        try
        {
            var s = _store.Get(id);
            if (s is null)
            {
                return "not_found";
            }

            try
            {
                await UpdateAsync(s, Config, true, true, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                s.Error = ex.Message;
                _store.SaveResult(s);
            }

            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Compares again the series whose episodes changed in the library, without asking TVmaze; only a series that is new
    /// is looked for there.
    /// </summary>
    /// <param name="ids">Series ids.</param>
    /// <returns>A task.</returns>
    public async Task LibraryChangedAsync(IReadOnlyCollection<string> ids)
    {
        if (_live is not null)
        {
            // An update is going through every series: it sees the changes by itself, or this look comes after it.
            await _gate.WaitAsync().ConfigureAwait(false);
            _gate.Release();
        }

        Sync();
        int asked = 0, again = 0;
        foreach (var id in ids.Select(_reader.Shown).Distinct(StringComparer.Ordinal))
        {
            if (_store.Get(id) is not { Follow: not 0 } s)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(s.Analysis))
            {
                Reanalyse(id);
                again++;
            }
            else if (asked++ < 20)
            {
                // Many new series at once (a first import) are left to the next update.
                await UpdateNewAsync(id).ConfigureAwait(false);
            }
        }

        _logger.LogInformation("Series Radar: the library changed: {Again} series compared again, {New} new ones looked for", again, Math.Min(asked, 20));
    }

    private async Task UpdateNewAsync(string id)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_store.Get(id) is { } s)
            {
                await UpdateAsync(s, Config, false, Followed(s), CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogDebug("Series Radar: {Id} left to the next update: {Message}", id, e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Recomputes a series from what TVmaze already said (after changing how it's followed).</summary>
    /// <param name="id">Series id.</param>
    public void Reanalyse(string id)
    {
        var s = _store.Get(id);
        var show = s is null ? null : Cached(s);
        if (s is not null && show is not null)
        {
            Analyse(s, show, Config);
            _store.SaveResult(s);
        }
    }

    /// <summary>Possible TVmaze matches for a series.</summary>
    /// <param name="id">Series id.</param>
    /// <param name="query">Text to search, or null for the series name.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>Candidates.</returns>
    public async Task<List<TvCandidate>> CandidatesAsync(string id, string? query, CancellationToken cancellationToken)
    {
        var s = _store.Get(id);
        var q = string.IsNullOrWhiteSpace(query) ? s?.Name : query;
        return string.IsNullOrWhiteSpace(q) ? new List<TvCandidate>() : (await _tvmaze.SearchAsync(q!, cancellationToken).ConfigureAwait(false)).Take(10).ToList();
    }

    /// <summary>Links a series to a TVmaze show by hand, then updates it.</summary>
    /// <param name="id">Series id.</param>
    /// <param name="tvmazeId">TVmaze id, or null to unlink.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>busy, not_found, or null.</returns>
    public async Task<string?> LinkAsync(string id, int? tvmazeId, CancellationToken cancellationToken)
    {
        var s = _store.Get(id);
        if (s is null)
        {
            return "not_found";
        }

        _store.SetMatch(id, tvmazeId, tvmazeId is null ? Unlinked : "manual", "[]");
        if (tvmazeId is null)
        {
            // Nothing of the old page stays behind.
            s.Status = s.Network = s.Url = s.Analysis = s.Error = string.Empty;
            s.CheckedAt = null;
            _store.SaveResult(s);
            return null;
        }

        return await UpdateOneAsync(id, cancellationToken).ConfigureAwait(false);
    }

    private static string Normalize(string? name)
    {
        var s = (name ?? string.Empty).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in s)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    /// <summary>The analysis of a series.</summary>
    /// <param name="s">The series.</param>
    /// <returns>The analysis, or null.</returns>
    public static Analysis? Read(SeriesRecord s)
    {
        try
        {
            return string.IsNullOrEmpty(s.Analysis) ? null : JsonSerializer.Deserialize<Analysis>(s.Analysis, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static TvShow? Cached(SeriesRecord s) => Read(s)?.Show;

    private async Task UpdateAsync(SeriesRecord s, PluginConfiguration config, bool force, bool full, CancellationToken cancellationToken)
    {
        // 1. Link to TVmaze. As long as there is no link it is looked for again every time: a series is often added before
        //    Jellyfin has its ids or its right name, or before TVmaze has its page. Unlinked by hand means leave it alone
        //    (before 1.0.9 that was written "none", with the address of the old page still there).
        if (s.TvmazeId is null && s.Match != Unlinked && !(s.Match == "none" && s.Url.Length > 0))
        {
            await MatchAsync(s, cancellationToken).ConfigureAwait(false);
            s = _store.Get(s.SeriesId) ?? s;
        }

        if (s.TvmazeId is not int tvId || !full)
        {
            return;
        }

        // 2. Ended series: ask TVmaze again only now and then; what you own is compared every time.
        var cached = Cached(s);
        var stale = s.CheckedAt is null || cached is null
            || !string.Equals(s.Status, "Ended", StringComparison.OrdinalIgnoreCase)
            || s.CheckedAt < DateTime.UtcNow.AddDays(-Math.Max(1, config.EndedRefreshDays));
        var show = force || stale ? await _tvmaze.ShowAsync(tvId, cancellationToken).ConfigureAwait(false) : cached;
        if (show is null)
        {
            s.Error = "TVmaze: show not found";
            _store.SaveResult(s);
            return;
        }

        if (force || stale)
        {
            s.CheckedAt = DateTime.UtcNow;
        }

        s.Error = string.Empty;
        Analyse(s, show, config);
        _store.SaveResult(s);
    }

    private async Task MatchAsync(SeriesRecord s, CancellationToken cancellationToken)
    {
        var (tvdb, imdb) = _reader.Ids(s.SeriesId);
        var id = await _tvmaze.LookupAsync(tvdb, imdb, cancellationToken).ConfigureAwait(false);
        if (id is not null)
        {
            _store.SetMatch(s.SeriesId, id, "auto", "[]");
            return;
        }

        var found = await _tvmaze.SearchAsync(s.Name, cancellationToken).ConfigureAwait(false);
        var name = Normalize(s.Name);
        var exact = found.Where(c => Normalize(c.Name) == name && (s.Year is null || c.Year is null || Math.Abs(c.Year.Value - s.Year.Value) <= 1)).ToList();
        if (exact.Count == 1)
        {
            _store.SetMatch(s.SeriesId, exact[0].Id, "auto", "[]");
        }
        else if (found.Count > 0)
        {
            _store.SetMatch(s.SeriesId, null, "ambiguous", JsonSerializer.Serialize((exact.Count > 1 ? exact : found).Take(5).ToList(), Json));
        }
        else
        {
            _store.SetMatch(s.SeriesId, null, "none", "[]");
        }
    }

    private void Analyse(SeriesRecord s, TvShow show, PluginConfiguration config)
    {
        var now = DateTime.UtcNow;
        var match = Numbering.Match(_reader.Owned(s.SeriesId), show.Episodes.Where(e => e.Number is not null).Select(e => (e.Season, e.Number!.Value)));
        var owned = match.Owned;
        var from = Math.Max(1, s.FromSeason);
        var eps = show.Episodes
            .Where(e => e.Number is not null && (e.Season > 0 || config.IncludeSpecials) && (e.Season >= from || (e.Season == 0 && config.IncludeSpecials)))
            .OrderBy(e => e.Season).ThenBy(e => e.Number).ToList();

        var a = new Analysis
        {
            Ended = string.Equals(show.Status, "Ended", StringComparison.OrdinalIgnoreCase),
            Show = show,
            Told = Read(s) is { } old && old.Show?.Id == show.Id ? old.Told : null,
            Straight = match.Straight,
            OddNumbers = show.Episodes.Count > 0 && Numbering.Differs(match) ? match.Odd : 0,
            Owned = eps.Count(e => owned.Contains((e.Season, e.Number!.Value)))
        };

        var missing = new List<(int Season, int Episode)>();
        foreach (var season in eps.GroupBy(e => e.Season))
        {
            var info = show.Seasons.FirstOrDefault(x => x.Number == season.Key);
            var gs = new GridSeason { N = season.Key, P = info?.Premiere };
            foreach (var e in season)
            {
                var n = e.Number!.Value;
                var have = owned.Contains((e.Season, n));
                string state;
                if (e.Airs is null)
                {
                    state = have ? "have" : "tba";
                }
                else if (e.Airs > now)
                {
                    state = have ? "have" : "future";
                }
                else
                {
                    a.Aired++;
                    if (have)
                    {
                        state = "have";
                    }
                    else
                    {
                        missing.Add((e.Season, n));
                        var isNew = e.Airs >= now.AddDays(-Math.Max(1, config.NewDays));
                        state = isNew ? "new" : "missing";
                        if (isNew && (!s.SeasonsOnly || n == 1))
                        {
                            a.New.Add(new EpisodeRef { Season = e.Season, Number = n, Name = e.Name, Airs = e.Airs });
                        }
                    }
                }

                var yours = match.Yours.TryGetValue((e.Season, n), out var y) ? y : default((int Season, int Episode)?);
                gs.Eps.Add(new GridEpisode { E = n, S = state, T = e.Name, D = e.Airs, YS = yours?.Season, YE = yours?.Episode });
            }

            a.Grid.Add(gs);
        }

        a.MissingCount = missing.Count;
        a.Missing = Describe(missing);

        var future = eps.Where(e => e.Airs > now && !owned.Contains((e.Season, e.Number!.Value)) && (!s.SeasonsOnly || e.Number == 1)).OrderBy(e => e.Airs).FirstOrDefault();
        if (future is not null)
        {
            a.Next = new EpisodeRef { Season = future.Season, Number = future.Number!.Value, Name = future.Name, Airs = future.Airs };
        }

        // A season after the last one that has started: announced, with or without a date.
        var lastStarted = eps.Where(e => e.Airs is not null && e.Airs <= now).Select(e => e.Season).DefaultIfEmpty(0).Max();
        var coming = show.Seasons.Where(x => x.Number > lastStarted && x.Number >= from).OrderBy(x => x.Number).FirstOrDefault();
        if (coming is not null && !a.Ended)
        {
            a.UpcomingSeason = coming.Number;
            a.UpcomingPremiere = coming.Premiere ?? eps.Where(e => e.Season == coming.Number && e.Airs is not null).Select(e => e.Airs).Min();
        }

        s.Status = show.Status;
        s.Network = show.Network;
        s.Url = show.Url;
        s.Analysis = JsonSerializer.Serialize(a, Json);
    }

    // "S02: E06–E07, E10 · S04: E01–E10"
    private static string Describe(List<(int Season, int Episode)> missing)
    {
        var parts = new List<string>();
        foreach (var season in missing.GroupBy(m => m.Season).OrderBy(g => g.Key))
        {
            var nums = season.Select(m => m.Episode).Distinct().OrderBy(n => n).ToList();
            var ranges = new List<string>();
            var start = nums[0];
            var prev = nums[0];
            foreach (var n in nums.Skip(1).Append(int.MaxValue))
            {
                if (n == prev + 1)
                {
                    prev = n;
                    continue;
                }

                ranges.Add(start == prev ? "E" + start.ToString("00", CultureInfo.InvariantCulture) : "E" + start.ToString("00", CultureInfo.InvariantCulture) + "\u2013E" + prev.ToString("00", CultureInfo.InvariantCulture));
                start = prev = n;
            }

            parts.Add("S" + season.Key.ToString("00", CultureInfo.InvariantCulture) + ": " + string.Join(", ", ranges));
        }

        return string.Join(" \u00b7 ", parts);
    }
}
