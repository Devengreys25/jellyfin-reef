using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>
/// What was heard in the short clips of a film (silences and doubtful lines heard again), kept by what is in the clip
/// and how it was heard: the same clip heard the same way says the same thing, so asking for the subtitles again, or
/// going on after a stop, takes only the clips never heard before.
/// </summary>
public sealed class ClipMemory
{
    private readonly string _path;
    private readonly object _lock = new();
    private readonly Dictionary<string, Kept> _kept;
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);
    private bool _changed;

    /// <summary>Initializes a new instance of the <see cref="ClipMemory"/> class.</summary>
    /// <param name="path">The file it is kept in.</param>
    public ClipMemory(string path)
    {
        _path = path;
        try
        {
            _kept = File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, Kept>>(File.ReadAllText(path)) ?? new() : new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            _kept = new();
        }
    }

    /// <summary>Gets how many clips it knows.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _kept.Count;
            }
        }
    }

    /// <summary>The name of a clip: what is in it and how it is heard.</summary>
    /// <param name="file">The clip.</param>
    /// <param name="how">Model, language and settings.</param>
    /// <returns>The key.</returns>
    public static string Key(string file, string how)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(File.ReadAllBytes(file));
        sha.AppendData(Encoding.UTF8.GetBytes("|" + how));
        return Convert.ToHexString(sha.GetHashAndReset())[..24];
    }

    /// <summary>What was heard in a clip.</summary>
    /// <param name="key">Its name.</param>
    /// <returns>The words, or null when it was never heard like this.</returns>
    public Transcript? Heard(string key) => Get(key) is { Words: { } words } k ? new Transcript(k.Language, words.ToList()) { Spoken = k.Spoken is null ? null : (k.Spoken, k.P) } : null;

    /// <summary>The language of a clip.</summary>
    /// <param name="key">Its name.</param>
    /// <returns>Code and how sure, or null when it was never asked.</returns>
    public (string Code, double P)? Language(string key) => Get(key) is { Words: null } k ? (k.Language, k.P) : null;

    /// <summary>Keeps what was heard in a clip.</summary>
    /// <param name="key">Its name.</param>
    /// <param name="heard">The words.</param>
    public void Put(string key, Transcript heard) => Put(key, new Kept(heard.Language, heard.Words, heard.Spoken?.P ?? 0, heard.Spoken?.Code));

    /// <summary>Keeps the language of a clip.</summary>
    /// <param name="key">Its name.</param>
    /// <param name="code">The language.</param>
    /// <param name="p">How sure.</param>
    public void Put(string key, string code, double p) => Put(key, new Kept(code, null, p));

    /// <summary>Writes it down.</summary>
    /// <param name="onlyUsed">Leave out what this job didn't need: clips of an older way to cut the film.</param>
    public void Save(bool onlyUsed = false)
    {
        lock (_lock)
        {
            if (onlyUsed)
            {
                foreach (var old in _kept.Keys.Where(k => !_used.Contains(k)).ToList())
                {
                    _kept.Remove(old);
                    _changed = true;
                }
            }

            if (!_changed)
            {
                return;
            }

            try
            {
                File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(_kept));
                File.Move(_path + ".tmp", _path, true);
                _changed = false;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Only time lost: the clips are heard again.
            }
        }
    }

    private Kept? Get(string key)
    {
        lock (_lock)
        {
            if (!_kept.TryGetValue(key, out var k))
            {
                return null;
            }

            _used.Add(key);
            return k;
        }
    }

    private void Put(string key, Kept what)
    {
        lock (_lock)
        {
            _kept[key] = what;
            _used.Add(key);
            _changed = true;
        }
    }

    /// <summary>What is kept of a clip.</summary>
    /// <param name="Language">The language written, or the one heard.</param>
    /// <param name="Words">The words; null when only the language was asked.</param>
    /// <param name="P">How sure Whisper was of the language.</param>
    private sealed record Kept(string Language, List<Word>? Words, double P, string? Spoken = null);
}
