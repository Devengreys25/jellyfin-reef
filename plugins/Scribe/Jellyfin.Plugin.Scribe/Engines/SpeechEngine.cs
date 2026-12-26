using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>What a speech engine heard in a piece of audio.</summary>
/// <param name="Language">The language it heard (ISO 639-1), or empty.</param>
/// <param name="Words">The words with their times, from the start of the piece.</param>
public sealed record Transcript(string Language, List<Word> Words)
{
    /// <summary>Gets which language is in the sound, whatever the one it was asked to write, and how sure the engine is; null when it
    /// doesn't say.</summary>
    public (string Code, double P)? Spoken { get; init; }
}

/// <summary>Turns speech into timed words.</summary>
public interface ISpeechEngine
{
    /// <summary>Gets the audio format the engine wants: wav (16 kHz mono) or mp3.</summary>
    string AudioFormat { get; }

    /// <summary>Gets what does the work: "cpu", "gpu:&lt;name&gt;" or "server".</summary>
    string Device { get; }

    /// <summary>Transcribes one piece of audio.</summary>
    /// <param name="audioPath">The audio file.</param>
    /// <param name="language">The spoken language (ISO 639-1), or null to detect it.</param>
    /// <param name="prompt">Names and context that help spelling.</param>
    /// <param name="toEnglish">Translate into English instead of transcribing.</param>
    /// <param name="progress">How far into the piece it is, 0 to 1, when the engine says so.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The words.</returns>
    Task<Transcript> TranscribeAsync(string audioPath, string? language, string prompt, bool toEnglish, IProgress<double>? progress, CancellationToken ct);
}

/// <summary>Progress told at once and in order; .NET's own class passes it on whenever it can.</summary>
/// <typeparam name="T">What is told.</typeparam>
/// <param name="tell">What to do with it.</param>
public sealed class Straight<T>(Action<T> tell) : IProgress<T>
{
    /// <inheritdoc />
    public void Report(T value) => tell(value);
}

/// <summary>Helpers shared by the engines.</summary>
public static class EngineText
{
    /// <summary>Spreads a segment's text over its time when the engine gave no word times.</summary>
    /// <param name="start">Segment start.</param>
    /// <param name="end">Segment end.</param>
    /// <param name="text">Segment text.</param>
    /// <returns>Approximate words.</returns>
    public static IEnumerable<Word> Spread(double start, double end, string text)
    {
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            yield break;
        }

        var total = parts.Sum(p => p.Length + 1.0);
        var t = start;
        foreach (var p in parts)
        {
            var d = (end - start) * ((p.Length + 1.0) / total);
            yield return new Word(t, t + d, p);
            t += d;
        }
    }

    /// <summary>ISO 639-1 code from what an engine reports ("it", "ita" or "italian").</summary>
    /// <param name="reported">The reported language.</param>
    /// <returns>The code, or empty.</returns>
    public static string Code(string? reported) => Languages.Find(reported)?.Code ?? (reported?.Length == 2 ? reported.ToLowerInvariant() : string.Empty);
}
