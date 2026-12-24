using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Jellyfin.Plugin.HealthCheck.Models;
using MediaBrowser.Common.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HealthCheck.Data;

/// <summary>
/// The plugin's own SQLite database: what each file looked like when checked, the problems found,
/// and the history of runs. It lives in Jellyfin's data folder, separate from Jellyfin's database.
/// </summary>
public class HealthStore
{
    private readonly object _lock = new();
    private readonly string _connectionString;
    private readonly ILogger<HealthStore> _logger;

    /// <summary>Initializes a new instance of the <see cref="HealthStore"/> class.</summary>
    /// <param name="paths">Application paths.</param>
    /// <param name="logger">Logger.</param>
    public HealthStore(IApplicationPaths paths, ILogger<HealthStore> logger)
    {
        _logger = logger;
        var folder = Path.Combine(paths.DataPath, "healthcheck");
        Directory.CreateDirectory(folder);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(folder, "healthcheck.db"),
            Cache = SqliteCacheMode.Private,
            Pooling = false
        }.ToString();
        Init();
    }

    /// <summary>Gets the state remembered for a file, or null.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The state.</returns>
    public FileState? GetState(string path)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT size, mtime, probe_ok, probe_duration, probe_error, probe_audio, deep_at, deep_ok, deep_size, deep_mtime FROM files WHERE path = $p";
            cmd.Parameters.AddWithValue("$p", path);
            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                return null;
            }

            return new FileState
            {
                Path = path,
                Size = r.GetInt64(0),
                MTime = r.GetInt64(1),
                ProbeOk = r.IsDBNull(2) ? null : r.GetInt64(2) == 1,
                ProbeDuration = r.IsDBNull(3) ? null : r.GetDouble(3),
                ProbeError = r.IsDBNull(4) ? null : r.GetString(4),
                ProbeAudio = r.IsDBNull(5) ? null : (int)r.GetInt64(5),
                DeepAt = r.IsDBNull(6) ? null : ParseDate(r.GetString(6)),
                DeepOk = r.IsDBNull(7) ? null : r.GetInt64(7) == 1,
                DeepSize = r.IsDBNull(8) ? 0 : r.GetInt64(8),
                DeepMTime = r.IsDBNull(9) ? 0 : r.GetInt64(9)
            };
        }
    }

    /// <summary>Saves what the quick check learnt about a file.</summary>
    /// <param name="s">The state.</param>
    public void SaveQuickState(FileState s)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = @"INSERT INTO files (path, size, mtime, probe_ok, probe_duration, probe_error, probe_audio)
                VALUES ($p, $s, $m, $ok, $d, $e, $a)
                ON CONFLICT(path) DO UPDATE SET size = $s, mtime = $m, probe_ok = $ok, probe_duration = $d, probe_error = $e, probe_audio = $a";
            cmd.Parameters.AddWithValue("$p", s.Path);
            cmd.Parameters.AddWithValue("$s", s.Size);
            cmd.Parameters.AddWithValue("$m", s.MTime);
            cmd.Parameters.AddWithValue("$ok", s.ProbeOk is null ? DBNull.Value : (s.ProbeOk.Value ? 1 : 0));
            cmd.Parameters.AddWithValue("$d", s.ProbeDuration is null ? DBNull.Value : s.ProbeDuration.Value);
            cmd.Parameters.AddWithValue("$e", (object?)s.ProbeError ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$a", s.ProbeAudio is null ? DBNull.Value : s.ProbeAudio.Value);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Records a deep check of a file.</summary>
    /// <param name="path">The path.</param>
    /// <param name="size">Size at the time.</param>
    /// <param name="mtime">Modification time at the time.</param>
    /// <param name="ok">Whether it decoded without errors.</param>
    public void SaveDeep(string path, long size, long mtime, bool ok)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = @"INSERT INTO files (path, size, mtime, deep_at, deep_ok, deep_size, deep_mtime)
                VALUES ($p, $s, $m, $at, $ok, $s, $m)
                ON CONFLICT(path) DO UPDATE SET deep_at = $at, deep_ok = $ok, deep_size = $s, deep_mtime = $m";
            cmd.Parameters.AddWithValue("$p", path);
            cmd.Parameters.AddWithValue("$s", size);
            cmd.Parameters.AddWithValue("$m", mtime);
            cmd.Parameters.AddWithValue("$at", Now());
            cmd.Parameters.AddWithValue("$ok", ok ? 1 : 0);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// Replaces the problems of one file for one mode with what was just found. Problems no longer
    /// there are removed; ones still there keep their first date and "ignored" mark.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="mode">"quick" or "deep".</param>
    /// <param name="found">What was found now.</param>
    /// <returns>The problems that are new.</returns>
    public List<Issue> ReplaceIssues(string path, string mode, IReadOnlyList<Issue> found) => ReplaceIssues(path, mode, found, null);

    /// <summary>Replaces the problems of a file for one mode, only among some kinds (others are left alone).</summary>
    /// <param name="path">The file.</param>
    /// <param name="mode">quick, deep or library.</param>
    /// <param name="found">What was found now.</param>
    /// <param name="onlyKinds">The kinds this check covers, or null for all.</param>
    /// <returns>The problems that are new.</returns>
    public List<Issue> ReplaceIssues(string path, string mode, IReadOnlyList<Issue> found, ISet<string>? onlyKinds)
    {
        if (onlyKinds is null && found.Count == 1 && found[0].Kind == IssueKind.FileMissing)
        {
            // A file that isn't there was not looked at: what was known of it, ignored or noted, waits for it to come
            // back. If it is gone for good, it goes with the title.
            onlyKinds = new HashSet<string>(StringComparer.Ordinal) { IssueKind.FileMissing };
        }

        var fresh = new List<Issue>();
        lock (_lock)
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            var existing = new Dictionary<string, long>(StringComparer.Ordinal);
            using (var sel = db.CreateCommand())
            {
                sel.Transaction = tx;
                sel.CommandText = "SELECT id, kind, sub FROM issues WHERE path = $p AND mode = $m";
                sel.Parameters.AddWithValue("$p", path);
                sel.Parameters.AddWithValue("$m", mode);
                using var r = sel.ExecuteReader();
                while (r.Read())
                {
                    if (onlyKinds is null || onlyKinds.Contains(r.GetString(1)))
                    {
                        existing[r.GetString(1) + "\n" + r.GetString(2)] = r.GetInt64(0);
                    }
                }
            }

            var now = Now();
            var keep = new HashSet<long>();
            foreach (var i in found)
            {
                var key = i.Kind + "\n" + i.SubPath;
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                if (existing.TryGetValue(key, out var id))
                {
                    keep.Add(id);
                    cmd.CommandText = "UPDATE issues SET severity = $sev, detail = $d, name = $n, library = $l, library_id = $lid, item_id = $iid, last_seen = $now WHERE id = $id";
                    cmd.Parameters.AddWithValue("$id", id);
                }
                else
                {
                    cmd.CommandText = @"INSERT INTO issues (path, sub, item_id, name, library, library_id, kind, severity, detail, mode, first_seen, last_seen, ignored)
                        VALUES ($p, $sub, $iid, $n, $l, $lid, $k, $sev, $d, $m, $now, $now, 0)";
                    cmd.Parameters.AddWithValue("$p", path);
                    cmd.Parameters.AddWithValue("$sub", i.SubPath);
                    cmd.Parameters.AddWithValue("$k", i.Kind);
                    cmd.Parameters.AddWithValue("$m", mode);
                    fresh.Add(i);
                }

                cmd.Parameters.AddWithValue("$sev", i.Severity);
                cmd.Parameters.AddWithValue("$d", i.Detail);
                cmd.Parameters.AddWithValue("$n", i.Name);
                cmd.Parameters.AddWithValue("$l", i.Library);
                cmd.Parameters.AddWithValue("$lid", i.LibraryId.ToString("N"));
                cmd.Parameters.AddWithValue("$iid", i.ItemId.ToString("N"));
                cmd.Parameters.AddWithValue("$now", now);
                cmd.ExecuteNonQuery();
            }

            foreach (var gone in existing.Values.Where(id => !keep.Contains(id)))
            {
                using var del = db.CreateCommand();
                del.Transaction = tx;
                del.CommandText = "DELETE FROM issues WHERE id = $id";
                del.Parameters.AddWithValue("$id", gone);
                del.ExecuteNonQuery();
            }

            tx.Commit();
        }

        return fresh;
    }

    /// <summary>The problems each channel still has to be told, because it didn't answer.</summary>
    /// <returns>Channel and problems.</returns>
    public Dictionary<string, List<Issue>> Untold()
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT channel, issues FROM untold";
            using var r = cmd.ExecuteReader();
            var result = new Dictionary<string, List<Issue>>(StringComparer.Ordinal);
            while (r.Read())
            {
                result[r.GetString(0)] = JsonSerializer.Deserialize<List<Issue>>(r.GetString(1)) ?? new List<Issue>();
            }

            return result;
        }
    }

    /// <summary>Remembers the problems each channel still has to be told.</summary>
    /// <param name="left">Channel and problems.</param>
    public void SetUntold(IReadOnlyDictionary<string, List<Issue>> left)
    {
        lock (_lock)
        {
            using var db = Open();
            using var all = db.BeginTransaction();
            using (var clear = db.CreateCommand())
            {
                clear.Transaction = all;
                clear.CommandText = "DELETE FROM untold";
                clear.ExecuteNonQuery();
            }

            foreach (var (channel, issues) in left)
            {
                using var add = db.CreateCommand();
                add.Transaction = all;
                add.CommandText = "INSERT INTO untold (channel, issues) VALUES ($c, $i)";
                add.Parameters.AddWithValue("$c", channel);
                add.Parameters.AddWithValue("$i", JsonSerializer.Serialize(issues));
                add.ExecuteNonQuery();
            }

            all.Commit();
        }
    }

    /// <summary>Of some problems, those still there: the others were fixed, or ignored, meanwhile.</summary>
    /// <param name="issues">The problems.</param>
    /// <returns>The ones left.</returns>
    public List<Issue> StillOpen(IEnumerable<Issue> issues)
    {
        lock (_lock)
        {
            using var db = Open();
            return issues.Where(i =>
            {
                using var cmd = db.CreateCommand();
                cmd.CommandText = "SELECT 1 FROM issues WHERE path = $p AND kind = $k AND sub = $s AND ignored = 0 LIMIT 1";
                cmd.Parameters.AddWithValue("$p", i.Path);
                cmd.Parameters.AddWithValue("$k", i.Kind);
                cmd.Parameters.AddWithValue("$s", i.SubPath);
                return cmd.ExecuteScalar() is not null;
            }).ToList();
        }
    }

    /// <summary>Forgets files (and their problems) that are no longer in any scanned library.</summary>
    /// <param name="stillThere">Paths seen in this full pass.</param>
    /// <param name="excluded">Libraries left out in the settings: what was ignored or noted there is kept for when they come back.</param>
    /// <returns>How many files were forgotten.</returns>
    public int Prune(ISet<string> stillThere, IEnumerable<string> excluded)
    {
        return PruneCore(stillThere, LibraryList(excluded));
    }

    // Library ids as they are stored, ready for an SQL list (letters and digits only: nothing else gets through).
    private static string LibraryList(IEnumerable<string> ids) =>
        string.Join(",", ids.Select(x => Guid.TryParse(x, out var id) ? "'" + id.ToString("N") + "'" : null).Where(x => x is not null));

    /// <summary>Forgets every check, so the next scans start from zero.</summary>
    /// <param name="keepIgnored">Keep the problems marked as ignored, so they stay ignored if found again.</param>
    public void Reset(bool keepIgnored)
    {
        lock (_lock)
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            foreach (var sql in new[] { "DELETE FROM files", "DELETE FROM runs", "DELETE FROM untold", keepIgnored ? "DELETE FROM issues WHERE ignored = 0 AND todo = 0" : "DELETE FROM issues" })
            {
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = sql;
                cmd.ExecuteNonQuery();
            }

            tx.Commit();
        }

        _logger.LogInformation("Health Check: all checks reset (ignored problems kept: {Keep})", keepIgnored);
    }

    private int PruneCore(ISet<string> stillThere, string aside)
    {
        var forget = "NOT (library_id IN (" + aside + ") AND (ignored = 1 OR todo = 1))";
        lock (_lock)
        {
            using var db = Open();
            var gone = new List<string>();
            using (var sel = db.CreateCommand())
            {
                sel.CommandText = "SELECT path FROM files UNION SELECT path FROM issues WHERE " + forget;
                using var r = sel.ExecuteReader();
                while (r.Read())
                {
                    var p = r.GetString(0);
                    if (!stillThere.Contains(p))
                    {
                        gone.Add(p);
                    }
                }
            }

            using var tx = db.BeginTransaction();
            foreach (var p in gone)
            {
                foreach (var sql in new[] { "DELETE FROM files WHERE path = $p", "DELETE FROM issues WHERE path = $p AND " + forget })
                {
                    using var cmd = db.CreateCommand();
                    cmd.Transaction = tx;
                    cmd.CommandText = sql;
                    cmd.Parameters.AddWithValue("$p", p);
                    cmd.ExecuteNonQuery();
                }
            }

            tx.Commit();
            return gone.Count;
        }
    }

    /// <summary>Lists problems, worst first.</summary>
    /// <param name="severity">Only this severity, or null.</param>
    /// <param name="libraryId">Only this library, or null.</param>
    /// <param name="kind">Only this kind, or null.</param>
    /// <param name="includeIgnored">Whether to include ignored ones.</param>
    /// <param name="limit">At most this many.</param>
    /// <returns>The problems.</returns>
    public List<Issue> ListIssues(string? severity, string? libraryId, string? kind, bool includeIgnored, int limit)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            var where = new List<string>();
            if (!string.IsNullOrEmpty(severity))
            {
                where.Add("severity = $sev");
                cmd.Parameters.AddWithValue("$sev", severity);
            }

            if (!string.IsNullOrEmpty(libraryId))
            {
                where.Add("library_id = $lid");
                cmd.Parameters.AddWithValue("$lid", libraryId);
            }

            if (!string.IsNullOrEmpty(kind))
            {
                where.Add("kind = $k");
                cmd.Parameters.AddWithValue("$k", kind);
            }

            if (!includeIgnored)
            {
                where.Add("ignored = 0");
            }

            cmd.CommandText = "SELECT id, path, sub, item_id, name, library, library_id, kind, severity, detail, mode, first_seen, last_seen, ignored, todo, note, todo_at FROM issues"
                + (where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : string.Empty)
                + " ORDER BY CASE severity WHEN 'error' THEN 0 WHEN 'warning' THEN 1 ELSE 2 END, last_seen DESC LIMIT $lim";
            cmd.Parameters.AddWithValue("$lim", Math.Clamp(limit, 1, 10000));
            var list = new List<Issue>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(ReadIssue(r));
            }

            return list;
        }
    }

    /// <summary>One problem.</summary>
    /// <param name="id">The problem.</param>
    /// <returns>The problem, or null.</returns>
    public Issue? GetIssue(long id)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT id, path, sub, item_id, name, library, library_id, kind, severity, detail, mode, first_seen, last_seen, ignored, todo, note, todo_at FROM issues WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            using var r = cmd.ExecuteReader();
            return r.Read() ? ReadIssue(r) : null;
        }
    }

    /// <summary>Paths that have problems of one mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The paths.</returns>
    public HashSet<string> PathsWithMode(string mode)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT path FROM issues WHERE mode = $m";
            cmd.Parameters.AddWithValue("$m", mode);
            var set = new HashSet<string>(StringComparer.Ordinal);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                set.Add(r.GetString(0));
            }

            return set;
        }
    }

    /// <summary>All the problems of one file, ignored ones too.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The problems.</returns>
    public List<Issue> IssuesForPath(string path)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT id, path, sub, item_id, name, library, library_id, kind, severity, detail, mode, first_seen, last_seen, ignored, todo, note, todo_at FROM issues WHERE path = $p ORDER BY CASE severity WHEN 'error' THEN 0 WHEN 'warning' THEN 1 ELSE 2 END";
            cmd.Parameters.AddWithValue("$p", path);
            var list = new List<Issue>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(ReadIssue(r));
            }

            return list;
        }
    }

    /// <summary>Removes a problem that was fixed.</summary>
    /// <param name="id">The problem.</param>
    public void DeleteIssue(long id)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "DELETE FROM issues WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Puts problems on the to-do list (or takes them off), optionally with a note.</summary>
    /// <param name="ids">The problems.</param>
    /// <param name="todo">On the list or not.</param>
    /// <param name="note">A note, or null to leave it as it is.</param>
    /// <returns>How many changed.</returns>
    public int SetTodo(IEnumerable<long> ids, bool todo, string? note)
    {
        lock (_lock)
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            var n = 0;
            foreach (var id in ids)
            {
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = note is null
                    ? "UPDATE issues SET todo = $t, todo_at = CASE WHEN $t = 1 THEN COALESCE(todo_at, $now) ELSE NULL END WHERE id = $id"
                    : "UPDATE issues SET todo = $t, note = $note, todo_at = CASE WHEN $t = 1 THEN COALESCE(todo_at, $now) ELSE NULL END WHERE id = $id";
                cmd.Parameters.AddWithValue("$t", todo ? 1 : 0);
                cmd.Parameters.AddWithValue("$now", Now());
                cmd.Parameters.AddWithValue("$id", id);
                if (note is not null)
                {
                    cmd.Parameters.AddWithValue("$note", note.Length > 2000 ? note.Substring(0, 2000) : note);
                }

                n += cmd.ExecuteNonQuery();
            }

            tx.Commit();
            return n;
        }
    }

    /// <summary>Ignores problems, or brings them back.</summary>
    /// <param name="ids">The problems.</param>
    /// <param name="ignored">True to ignore them.</param>
    /// <returns>How many changed.</returns>
    public int SetIgnored(IEnumerable<long> ids, bool ignored)
    {
        lock (_lock)
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "UPDATE issues SET ignored = $i WHERE id = $id";
            cmd.Parameters.AddWithValue("$i", ignored ? 1 : 0);
            var one = cmd.Parameters.AddWithValue("$id", 0L);
            var n = 0;
            foreach (var id in ids)
            {
                one.Value = id;
                n += cmd.ExecuteNonQuery();
            }

            tx.Commit();
            return n;
        }
    }

    /// <summary>Counts of problems (not ignored) by severity, plus file counts.</summary>
    /// <param name="excluded">Libraries left out in the settings, not counted.</param>
    /// <returns>Name to count.</returns>
    public Dictionary<string, long> Counts(IEnumerable<string> excluded)
    {
        var shown = " AND library_id NOT IN (" + LibraryList(excluded) + ")";
        lock (_lock)
        {
            using var db = Open();
            var result = new Dictionary<string, long> { ["error"] = 0, ["warning"] = 0, ["info"] = 0, ["ignored"] = 0, ["todo"] = 0, ["files"] = 0, ["deepChecked"] = 0 };
            foreach (var (sql, key) in new[]
            {
                ("SELECT severity, COUNT(*) FROM issues WHERE ignored = 0" + shown + " GROUP BY severity", (string?)null),
                ("SELECT 'ignored', COUNT(*) FROM issues WHERE ignored = 1" + shown, null),
                ("SELECT 'todo', COUNT(*) FROM issues WHERE todo = 1" + shown, null),
                ("SELECT 'files', COUNT(*) FROM files", null),
                ("SELECT 'deepChecked', COUNT(*) FROM files WHERE deep_at IS NOT NULL", null)
            })
            {
                using var cmd = db.CreateCommand();
                cmd.CommandText = sql;
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    result[r.GetString(0)] = r.GetInt64(1);
                }
            }

            return result;
        }
    }

    /// <summary>The libraries that have problems (id to name).</summary>
    /// <returns>The libraries.</returns>
    public Dictionary<string, string> LibrariesWithIssues()
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT library_id, library FROM issues ORDER BY library";
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                d[r.GetString(0)] = r.GetString(1);
            }

            return d;
        }
    }

    /// <summary>Starts recording a run.</summary>
    /// <param name="mode">"quick" or "deep".</param>
    /// <returns>The run id.</returns>
    public long StartRun(string mode)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "INSERT INTO runs (mode, started, status, files, issues, new_issues) VALUES ($m, $s, 'running', 0, 0, 0); SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("$m", mode);
            cmd.Parameters.AddWithValue("$s", Now());
            return (long)(cmd.ExecuteScalar() ?? 0L);
        }
    }

    /// <summary>Finishes recording a run.</summary>
    /// <param name="id">The run.</param>
    /// <param name="files">Files checked.</param>
    /// <param name="issues">Problems found.</param>
    /// <param name="newIssues">New problems.</param>
    /// <param name="status">"ok", "cancelled" or "failed".</param>
    public void FinishRun(long id, int files, int issues, int newIssues, string status)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "UPDATE runs SET finished = $f, files = $fi, issues = $i, new_issues = $n, status = $st WHERE id = $id";
            cmd.Parameters.AddWithValue("$f", Now());
            cmd.Parameters.AddWithValue("$fi", files);
            cmd.Parameters.AddWithValue("$i", issues);
            cmd.Parameters.AddWithValue("$n", newIssues);
            cmd.Parameters.AddWithValue("$st", status);
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>The last run of a mode.</summary>
    /// <param name="mode">"quick" or "deep".</param>
    /// <returns>The run, or null.</returns>
    public RunInfo? LastRun(string mode)
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT started, finished, files, issues, new_issues, status FROM runs WHERE mode = $m ORDER BY id DESC LIMIT 1";
            cmd.Parameters.AddWithValue("$m", mode);
            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                return null;
            }

            return new RunInfo
            {
                Mode = mode,
                Started = ParseDate(r.GetString(0)),
                Finished = r.IsDBNull(1) ? null : ParseDate(r.GetString(1)),
                Files = (int)r.GetInt64(2),
                Issues = (int)r.GetInt64(3),
                NewIssues = (int)r.GetInt64(4),
                Status = r.GetString(5)
            };
        }
    }

    private static Issue ReadIssue(SqliteDataReader r)
    {
        return new Issue
        {
            Id = r.GetInt64(0),
            Path = r.GetString(1),
            SubPath = r.GetString(2),
            ItemId = Guid.TryParse(r.GetString(3), out var iid) ? iid : Guid.Empty,
            Name = r.GetString(4),
            Library = r.GetString(5),
            LibraryId = Guid.TryParse(r.GetString(6), out var lid) ? lid : Guid.Empty,
            Kind = r.GetString(7),
            Severity = r.GetString(8),
            Detail = r.GetString(9),
            Mode = r.GetString(10),
            FirstSeen = ParseDate(r.GetString(11)),
            LastSeen = ParseDate(r.GetString(12)),
            Ignored = r.GetInt64(13) == 1,
            Todo = r.GetInt64(14) == 1,
            Note = r.IsDBNull(15) ? string.Empty : r.GetString(15),
            TodoAt = r.IsDBNull(16) ? null : ParseDate(r.GetString(16))
        };
    }

    private static string Now() => DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);

    private static DateTime ParseDate(string s) =>
        DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d : DateTime.MinValue;

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(_connectionString);
        db.Open();
        return db;
    }

    private void Init()
    {
        lock (_lock)
        {
            using var db = Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = @"
PRAGMA journal_mode = WAL;
CREATE TABLE IF NOT EXISTS files (
    path TEXT PRIMARY KEY,
    size INTEGER NOT NULL DEFAULT 0,
    mtime INTEGER NOT NULL DEFAULT 0,
    probe_ok INTEGER,
    probe_duration REAL,
    probe_error TEXT,
    probe_audio INTEGER,
    deep_at TEXT,
    deep_ok INTEGER,
    deep_size INTEGER,
    deep_mtime INTEGER
);
CREATE TABLE IF NOT EXISTS issues (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    path TEXT NOT NULL,
    sub TEXT NOT NULL DEFAULT '',
    item_id TEXT NOT NULL DEFAULT '',
    name TEXT NOT NULL DEFAULT '',
    library TEXT NOT NULL DEFAULT '',
    library_id TEXT NOT NULL DEFAULT '',
    kind TEXT NOT NULL,
    severity TEXT NOT NULL,
    detail TEXT NOT NULL DEFAULT '',
    mode TEXT NOT NULL,
    first_seen TEXT NOT NULL,
    last_seen TEXT NOT NULL,
    ignored INTEGER NOT NULL DEFAULT 0,
    UNIQUE (path, mode, kind, sub)
);
CREATE TABLE IF NOT EXISTS untold (
    channel TEXT PRIMARY KEY,
    issues TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS issues_filter ON issues (severity, library_id, kind, ignored);
CREATE TABLE IF NOT EXISTS runs (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    mode TEXT NOT NULL,
    started TEXT NOT NULL,
    finished TEXT,
    files INTEGER NOT NULL DEFAULT 0,
    issues INTEGER NOT NULL DEFAULT 0,
    new_issues INTEGER NOT NULL DEFAULT 0,
    status TEXT NOT NULL
);";
            cmd.ExecuteNonQuery();

            // 1.0.8: to-do list.
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var info = db.CreateCommand())
            {
                info.CommandText = "PRAGMA table_info(issues)";
                using var r = info.ExecuteReader();
                while (r.Read())
                {
                    columns.Add(r.GetString(1));
                }
            }

            foreach (var (name, sql) in new[]
            {
                ("todo", "ALTER TABLE issues ADD COLUMN todo INTEGER NOT NULL DEFAULT 0"),
                ("note", "ALTER TABLE issues ADD COLUMN note TEXT NOT NULL DEFAULT ''"),
                ("todo_at", "ALTER TABLE issues ADD COLUMN todo_at TEXT")
            })
            {
                if (!columns.Contains(name))
                {
                    using var alter = db.CreateCommand();
                    alter.CommandText = sql;
                    alter.ExecuteNonQuery();
                }
            }

            // Before 1.0.14 the deep check took ffmpeg's complaints about its own output for damage in the film: forget those
            // results, so the next deep check looks at those films again.
            using (var again = db.CreateCommand())
            {
                again.CommandText = @"
UPDATE files SET deep_at = NULL, deep_ok = NULL WHERE path IN (SELECT path FROM issues WHERE mode = 'deep' AND detail LIKE '%increasing dts to muxer%');
DELETE FROM issues WHERE mode = 'deep' AND detail LIKE '%increasing dts to muxer%';";
                again.ExecuteNonQuery();
            }

            _logger.LogInformation("Health Check: database ready");
        }
    }
}
