using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Jellyfin.Plugin.PopcornMatch.Services;

/// <summary>
/// Security helpers for guests (people without a Jellyfin account): random tokens, hashing,
/// and limits on how often someone can knock.
/// </summary>
public static class GuestGate
{
    /// <summary>Header that carries a guest's secret.</summary>
    public const string Header = "X-PopcornMatch-Guest";

    private static readonly ConcurrentDictionary<string, Window> _windows = new(StringComparer.Ordinal);

    /// <summary>A new random token: 256 bits, URL safe.</summary>
    /// <returns>The token.</returns>
    public static string NewToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>
    /// Hash of a token. Only hashes are kept in memory, so a token can't be read back from the
    /// server; tokens of the wrong shape give null without any lookup.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <returns>The hash in hex, or null.</returns>
    public static string? Hash(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length != 43)
        {
            return null;
        }

        foreach (var ch in token)
        {
            if (!(char.IsAsciiLetterOrDigit(ch) || ch == '-' || ch == '_'))
            {
                return null;
            }
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
    }

    /// <summary>Counts one attempt; false once the limit for this key and window is reached.</summary>
    /// <param name="key">What to count (for example "join:" plus the address).</param>
    /// <param name="limit">Attempts allowed.</param>
    /// <param name="window">Length of the window.</param>
    /// <returns>True if allowed.</returns>
    public static bool Allow(string key, int limit, TimeSpan window)
    {
        var now = DateTime.UtcNow;
        if (_windows.Count > 5000)
        {
            foreach (var pair in _windows)
            {
                if (now - pair.Value.Start > TimeSpan.FromHours(1))
                {
                    _windows.TryRemove(pair.Key, out _);
                }
            }
        }

        var w = _windows.AddOrUpdate(
            key,
            _ => new Window(now, 1),
            (_, old) => now - old.Start > window ? new Window(now, 1) : old with { Count = old.Count + 1 });
        return w.Count <= limit;
    }

    /// <summary>Cleans a display name: printable characters only, at most 24.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The clean name, or null if nothing is left.</returns>
    public static string? CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var sb = new StringBuilder();
        foreach (var ch in name.Trim())
        {
            if (char.IsControl(ch) || ch == '<' || ch == '>' || char.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.Format)
            {
                continue;
            }

            sb.Append(ch);
            if (sb.Length >= 24)
            {
                break;
            }
        }

        var clean = sb.ToString().Trim();
        return clean.Length == 0 ? null : clean;
    }

    private sealed record Window(DateTime Start, int Count);
}
