using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>One spoken word with its time, as the speech engine returns it.</summary>
/// <param name="Start">Start, in seconds.</param>
/// <param name="End">End, in seconds.</param>
/// <param name="Text">The word, with the punctuation attached to it.</param>
/// <param name="P">How sure the engine is of it, 0 to 1 (1 when the engine doesn't say).</param>
public sealed record Word(double Start, double End, string Text, double P = 1)
{
    /// <summary>Gets a value indicating whether two engines wrote it the same: hardly ever wrong.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Both { get; init; }

    /// <summary>Gets a value indicating whether its time comes from the sound, and not from a guess.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Exact { get; init; }
}

/// <summary>One subtitle on screen.</summary>
public sealed class Cue
{
    /// <summary>Gets or sets the start, in seconds.</summary>
    public double Start { get; set; }

    /// <summary>Gets or sets the end, in seconds.</summary>
    public double End { get; set; }

    /// <summary>Gets or sets the lines shown (one or two).</summary>
    public List<string> Lines { get; set; } = new();

    /// <summary>Gets or sets when each word is said (what is between spaces), when it is known: subtitles made from the sound,
    /// in the language spoken.</summary>
    public List<Moment>? Moments { get; set; }

    /// <summary>Gets or sets what in it Scribe isn't sure of, to ask whoever watches the film.</summary>
    public List<Ask>? Asks { get; set; }

    /// <summary>Gets the text on one line.</summary>
    public string Text => string.Join(" ", Lines);

    /// <summary>Gets the duration, in seconds.</summary>
    public double Duration => Math.Max(0, End - Start);
}

/// <summary>
/// How subtitles are cut, in the spirit of the professional style guides (Netflix Timed Text Style Guide):
/// short lines, at most two of them, a reading speed people can follow, and no flashing subtitles.
/// </summary>
public sealed class SubtitleRules
{
    /// <summary>Gets or sets the most characters on a line (Netflix: 42).</summary>
    public int MaxCharsPerLine { get; set; } = 42;

    /// <summary>Gets or sets the most lines on screen.</summary>
    public int MaxLines { get; set; } = 2;

    /// <summary>Gets or sets the most characters per second (adults: 17, children: 13).</summary>
    public double MaxCps { get; set; } = 17;

    /// <summary>Gets or sets the shortest time on screen, in seconds (Netflix: 5/6 s).</summary>
    public double MinDuration { get; set; } = 0.833;

    /// <summary>Gets or sets the longest time on screen, in seconds.</summary>
    public double MaxDuration { get; set; } = 7;

    /// <summary>Gets or sets the gap left between two subtitles, in seconds (two frames).</summary>
    public double MinGap { get; set; } = 0.083;

    /// <summary>Gets or sets the pause that always starts a new subtitle, in seconds.</summary>
    public double PauseSplit { get; set; } = 0.7;

    /// <summary>Gets or sets how long a subtitle stays after the last word, in seconds.</summary>
    public double HangTime { get; set; } = 0.3;

    /// <summary>Gets or sets the gap under which two subtitles are joined in time ("closing gaps").</summary>
    public double CloseGap { get; set; } = 0.5;

    /// <summary>Gets the most characters in one subtitle.</summary>
    public int MaxChars => MaxCharsPerLine * Math.Max(1, MaxLines);
}
