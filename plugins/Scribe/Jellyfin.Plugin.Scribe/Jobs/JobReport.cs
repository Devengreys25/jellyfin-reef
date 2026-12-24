using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>
/// The notes of one job, as plain text: the settings, the names looked for, what was heard the first time and how
/// sure Whisper was of it, and why each doubtful line was kept, changed or taken out. When a subtitle is wrong, the
/// reason is in here. Made and kept on the server; nobody gets it unless you send it.
/// </summary>
public sealed class JobReport
{
    // About three films' worth of notes: a runaway job can't fill the disk.
    private const int Longest = 3_000_000;
    private readonly StringBuilder _text = new();

    /// <summary>Gets a value indicating whether anything was noted.</summary>
    public bool Any => _text.Length > 0;

    /// <summary>Starts a part.</summary>
    /// <param name="title">Its title.</param>
    public void Part(string title) => Add("\n== " + title + " ==");

    /// <summary>Notes a line.</summary>
    /// <param name="line">The line.</param>
    public void Add(string line)
    {
        if (_text.Length < Longest)
        {
            _text.Append(line).Append('\n');
        }
    }

    /// <summary>Notes what was heard, a sentence a line, with its time and how sure Whisper was.</summary>
    /// <param name="title">What it is.</param>
    /// <param name="words">The words.</param>
    public void Heard(string title, IReadOnlyList<Word> words)
    {
        Part(title + " (" + words.Count.ToString(CultureInfo.InvariantCulture) + " words)");
        var cur = new List<Word>();
        void Close()
        {
            if (cur.Count > 0)
            {
                Add(TimeSpan.FromSeconds(Math.Max(0, cur[0].Start)).ToString(@"h\:mm\:ss\.f", CultureInfo.InvariantCulture) + " " + cur.Average(w => w.P).ToString("0.00", CultureInfo.InvariantCulture) + "  " + string.Join(' ', cur.Select(w => w.Text)));
                cur.Clear();
            }
        }

        foreach (var w in words)
        {
            if (cur.Count > 0 && (w.Start - cur[^1].End > 1.5 || cur.Count >= 40))
            {
                Close();
            }

            cur.Add(w);
            if (w.Text.TrimEnd('"', '»', '”', ')') is var t && (t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') || t.EndsWith('…')))
            {
                Close();
            }
        }

        Close();
    }

    /// <summary>Saves the notes.</summary>
    /// <param name="path">The file.</param>
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, _text.ToString().TrimStart('\n'));
    }
}
