using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MediaBrowser.Common.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SeriesRadar.Data;

/// <summary>One series of the libraries, with what the radar knows about it.</summary>
public sealed class SeriesRecord
{
    /// <summary>Gets or sets Jellyfin's series id ("N" format).</summary>
    public string SeriesId { get; set; } = string.Empty;

    /// <summary>Gets or sets the name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the folder.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Gets or sets the library name.</summary>
    public string Library { get; set; } = string.Empty;

    /// <summary>Gets or sets the library id ("N").</summary>
    public string LibraryId { get; set; } = string.Empty;

    /// <summary>Gets or sets the first-air year.</summary>
    public int? Year { get; set; }

    /// <summary>Gets or sets the TVmaze show id.</summary>
    public int? TvmazeId { get; set; }

    /// <summary>Gets or sets how it was matched: pending, auto, manual, ambiguous or none.</summary>
    public string Match { get; set; } = "pending";

    /// <summary>Gets or sets possible TVmaze matches (JSON), when ambiguous.</summary>
    public string Candidates { get; set; } = "[]";

    /// <summary>Gets or sets 1 = follow, 0 = ignore, null = as the follow mode says.</summary>
    public int? Follow { get; set; }

    /// <summary>Gets or sets the first season you care about (1 = all).</summary>
    public int FromSeason { get; set; } = 1;

    /// <summary>Gets or sets a value indicating whether only new seasons matter (no single episodes).</summary>
    public bool SeasonsOnly { get; set; }

    /// <summary>Gets or sets TVmaze's status (Running, Ended, To Be Determined, In Development...).</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Gets or sets the network or streaming service.</summary>
    public string Network { get; set; } = string.Empty;

    /// <summary>Gets or sets the TVmaze page.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Gets or sets the result of the last analysis (JSON).</summary>
    public string Analysis { get; set; } = string.Empty;

    /// <summary>Gets or sets when TVmaze was last asked.</summary>
    public DateTime? CheckedAt { get; set; }

    /// <summary>Gets or sets the last error, if any.</summary>
    public string Error { get; set; } = string.Empty;

    /// <summary>Gets or sets when it left the libraries, for a series kept only for what was chosen about it.</summary>
    public DateTime? Gone { get; set; }

    /// <summary>Gets a value indicating whether something was chosen by hand for it.</summary>
    public bool Chosen => Follow is not null || FromSeason > 1 || SeasonsOnly || Match is "manual" or Radar.RadarService.Unlinked;
}

/// <summary>The plugin's own SQLite database, in Jellyfin's data folder.</summary>
public class RadarStore
{
    private const string Columns = "series_id, name, path, library, library_id, year, tvmaze_id, match, candidates, follow, from_season, seasons_only, status, network, url, analysis, checked_at, error, gone";

    // How long the choices about a series outlive it: a library removed and added again, a disk away for a while.
    private static readonly TimeSpan KeepChoices = TimeSpan.FromDays(90);
    private readonly object _lock = new();
    private readonly string _connectionString;

    /// <summary>Initializes a new instance of the <see cref="RadarStore"/> class.</summary>
    /// <param name="paths">Application paths.</param>
    /// <param name="logger">Logger.</param>
    public RadarStore(IApplicationPaths paths, ILogger<RadarStore> logger)
    {
        var folder = System.IO.Path.Combine(paths.DataPath, "seriesradar");
        Directory.CreateDirectory(folder);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = System.IO.Path.Combine(folder, "seriesradar.db"),
            Cache = SqliteCacheMode.Private,
            Pooling = false
        }.ToString();
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = @"
PRAGMA journal_mode = WAL;
CREATE TABLE IF NOT EXISTS series (
  series_id TEXT PRIMARY KEY, name TEXT NOT NULL, path TEXT NOT NULL, library TEXT NOT NULL, library_id TEXT NOT NULL,
  year INTEGER, tvmaze_id INTEGER, match TEXT NOT NULL DEFAULT 'pending', candidates TEXT NOT NULL DEFAULT '[]',
  follow INTEGER, from_season INTEGER NOT NULL DEFAULT 1, seasons_only INTEGER NOT NULL DEFAULT 0,
  status TEXT NOT NULL DEFAULT '', network TEXT NOT NULL DEFAULT '', url TEXT NOT NULL DEFAULT '',
  analysis TEXT NOT NULL DEFAULT '', checked_at TEXT, error TEXT NOT NULL DEFAULT '');
CREATE TABLE IF NOT EXISTS meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);";
            cmd.ExecuteNonQuery();
            using var has = db.CreateCommand();
            has.CommandText = "SELECT COUNT(*) FROM pragma_table_info('series') WHERE name = 'gone'";
            if (Convert.ToInt64(has.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
            {
                using var add = db.CreateCommand();
                add.CommandText = "ALTER TABLE series ADD COLUMN gone TEXT";
                add.ExecuteNonQuery();
            }
        }

        logger.LogInformation("Series Radar: database ready");
    }

    /// <summary>Every series, except those of the libraries left out in the settings.</summary>
    /// <returns>The series, by name.</returns>
    public List<SeriesRecord> All()
    {
        var aside = LibraryKeys(Plugin.Instance?.Configuration.ExcludedLibraries ?? Array.Empty<string>());
        return Rows().Where(s => s.Gone is null && !aside.Contains(s.LibraryId)).ToList();
    }

    private static HashSet<string> LibraryKeys(IEnumerable<string> ids) =>
        ids.Select(x => x.Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);

    private List<SeriesRecord> Rows()
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT " + Columns + " FROM series ORDER BY name";
            var list = new List<SeriesRecord>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(Read(r));
            }

            return list;
        }
    }

    /// <summary>One series.</summary>
    /// <param name="id">Series id.</param>
    /// <returns>The series, or null.</returns>
    public SeriesRecord? Get(string id)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT " + Columns + " FROM series WHERE series_id = $id AND gone IS NULL";
            cmd.Parameters.AddWithValue("$id", id);
            using var r = cmd.ExecuteReader();
            return r.Read() ? Read(r) : null;
        }
    }

    /// <summary>
    /// Brings the list in line with the libraries: adds new series, updates names and paths, removes those gone.
    /// What was chosen for a series (followed or not, from which season, its TVmaze page) survives when its folder is
    /// moved, which gives it a new id in Jellyfin, when its library is left out for a while, and for three months when
    /// it leaves the libraries: removing a library and adding it again is how many put one right.
    /// </summary>
    /// <param name="present">The series in the libraries now.</param>
    /// <param name="excluded">Libraries not to look at: their series are kept aside, not forgotten.</param>
    public void Sync(IReadOnlyList<SeriesRecord> present, IReadOnlyCollection<string> excluded)
    {
        lock (_lock)
        {
            var before = Rows();
            var aside = LibraryKeys(excluded);
            using var db = Open();
            using var tx = db.BeginTransaction();
            var keep = present.Select(s => s.SeriesId).ToHashSet(StringComparer.Ordinal);
            var known = before.Select(s => s.SeriesId).ToHashSet(StringComparer.Ordinal);
            var missing = before.Where(s => !keep.Contains(s.SeriesId) && !aside.Contains(s.LibraryId)).ToList();
            foreach (var s in present)
            {
                // Here already, but the choices were made on another folder of the same series, which now goes with this one.
                var here = known.Contains(s.SeriesId);
                var was = here && before.First(b => b.SeriesId == s.SeriesId).Chosen ? new List<SeriesRecord>()
                    : missing.Where(m => (!here || (m.Chosen && m.Gone is null && m.LibraryId == s.LibraryId)) && string.Equals(m.Name, s.Name, StringComparison.OrdinalIgnoreCase) && (m.Year is null || s.Year is null || m.Year == s.Year)).ToList();
                if (was.Count > 1)
                {
                    was = was.Where(m => m.Gone is null).ToList();
                }

                if (was.Count == 1)
                {
                    missing.Remove(was[0]);
                    if (here)
                    {
                        using var place = db.CreateCommand();
                        place.Transaction = tx;
                        place.CommandText = "DELETE FROM series WHERE series_id = $id";
                        place.Parameters.AddWithValue("$id", s.SeriesId);
                        place.ExecuteNonQuery();
                    }

                    using var move = db.CreateCommand();
                    move.Transaction = tx;
                    move.CommandText = "UPDATE series SET series_id = $id WHERE series_id = $old";
                    move.Parameters.AddWithValue("$id", s.SeriesId);
                    move.Parameters.AddWithValue("$old", was[0].SeriesId);
                    move.ExecuteNonQuery();
                }

                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = @"INSERT INTO series (series_id, name, path, library, library_id, year) VALUES ($id, $n, $p, $l, $lid, $y)
ON CONFLICT(series_id) DO UPDATE SET name = $n, path = $p, library = $l, library_id = $lid, year = $y, gone = NULL";
                cmd.Parameters.AddWithValue("$id", s.SeriesId);
                cmd.Parameters.AddWithValue("$n", s.Name);
                cmd.Parameters.AddWithValue("$p", s.Path);
                cmd.Parameters.AddWithValue("$l", s.Library);
                cmd.Parameters.AddWithValue("$lid", s.LibraryId);
                cmd.Parameters.AddWithValue("$y", (object?)s.Year ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }

            var now = DateTime.UtcNow;
            foreach (var m in missing)
            {
                var kept = m.Chosen && (m.Gone is null || now - m.Gone < KeepChoices);
                if (kept && m.Gone is not null)
                {
                    continue;
                }

                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = kept ? "UPDATE series SET gone = $now WHERE series_id = $id" : "DELETE FROM series WHERE series_id = $id";
                cmd.Parameters.AddWithValue("$id", m.SeriesId);
                if (kept)
                {
                    cmd.Parameters.AddWithValue("$now", now.ToString("o", CultureInfo.InvariantCulture));
                }

                cmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
    }

    /// <summary>Records how a series was matched to TVmaze.</summary>
    /// <param name="id">Series id.</param>
    /// <param name="tvmazeId">TVmaze id, or null.</param>
    /// <param name="match">auto, manual, ambiguous or none.</param>
    /// <param name="candidates">Possible matches (JSON).</param>
    public void SetMatch(string id, int? tvmazeId, string match, string candidates)
    {
        Exec(
            "UPDATE series SET tvmaze_id = $t, match = $m, candidates = $c, analysis = CASE WHEN COALESCE(tvmaze_id, -1) = COALESCE($t, -1) THEN analysis ELSE '' END WHERE series_id = $id",
            ("$id", id),
            ("$t", (object?)tvmazeId ?? DBNull.Value),
            ("$m", match),
            ("$c", candidates));
    }

    /// <summary>Sets whether and how a series is followed.</summary>
    /// <param name="id">Series id.</param>
    /// <param name="follow">1, 0 or null.</param>
    /// <param name="fromSeason">First season that matters.</param>
    /// <param name="seasonsOnly">Only new seasons matter.</param>
    public void SetFollow(string id, int? follow, int fromSeason, bool seasonsOnly)
    {
        Exec(
            "UPDATE series SET follow = $f, from_season = $s, seasons_only = $o WHERE series_id = $id",
            ("$id", id),
            ("$f", (object?)follow ?? DBNull.Value),
            ("$s", Math.Max(1, fromSeason)),
            ("$o", seasonsOnly ? 1 : 0));
    }

    /// <summary>Saves what TVmaze said and the analysis.</summary>
    /// <param name="s">The series with the new values.</param>
    public void SaveResult(SeriesRecord s)
    {
        Exec(
            "UPDATE series SET status = $st, network = $n, url = $u, analysis = $a, checked_at = $c, error = $e WHERE series_id = $id",
            ("$id", s.SeriesId),
            ("$st", s.Status),
            ("$n", s.Network),
            ("$u", s.Url),
            ("$a", s.Analysis),
            ("$c", s.CheckedAt?.ToString("o", CultureInfo.InvariantCulture) ?? (object)DBNull.Value),
            ("$e", s.Error));
    }

    /// <summary>Reads a stored value.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The value, or null.</returns>
    public string? GetMeta(string key)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT value FROM meta WHERE key = $k";
            cmd.Parameters.AddWithValue("$k", key);
            return cmd.ExecuteScalar() as string;
        }
    }

    /// <summary>Stores a value.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    public void SetMeta(string key, string value)
    {
        Exec("INSERT INTO meta (key, value) VALUES ($k, $v) ON CONFLICT(key) DO UPDATE SET value = $v", ("$k", key), ("$v", value));
    }

    private static SeriesRecord Read(SqliteDataReader r) => new()
    {
        SeriesId = r.GetString(0),
        Name = r.GetString(1),
        Path = r.GetString(2),
        Library = r.GetString(3),
        LibraryId = r.GetString(4),
        Year = r.IsDBNull(5) ? null : (int)r.GetInt64(5),
        TvmazeId = r.IsDBNull(6) ? null : (int)r.GetInt64(6),
        Match = r.GetString(7),
        Candidates = r.GetString(8),
        Follow = r.IsDBNull(9) ? null : (int)r.GetInt64(9),
        FromSeason = (int)r.GetInt64(10),
        SeasonsOnly = r.GetInt64(11) == 1,
        Status = r.GetString(12),
        Network = r.GetString(13),
        Url = r.GetString(14),
        Analysis = r.GetString(15),
        CheckedAt = r.IsDBNull(16) ? null : DateTime.Parse(r.GetString(16), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        Error = r.GetString(17),
        Gone = r.IsDBNull(18) ? null : DateTime.Parse(r.GetString(18), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
    };

    private void Exec(string sql, params (string Name, object Value)[] args)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (name, value) in args)
            {
                cmd.Parameters.AddWithValue(name, value);
            }

            cmd.ExecuteNonQuery();
        }
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(_connectionString);
        db.Open();
        return db;
    }
}
