using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Which part of a film's sound to listen to. In 5.1 and 7.1 mixes the dialogue lives in the centre speaker, music
/// and effects mostly in the others: listening to the centre alone, Whisper hears the voices with far less under them.
/// In stereo ffmpeg's dialogue filter pulls out what both sides share (the voices) into a centre of its own.
/// Measured in stereo on people around a table and on a battle, Whisper gets as many words wrong with the filter as
/// without: it neither helps nor harms.
/// </summary>
public static class AudioFocus
{
    /// <summary>The ffmpeg audio filter that keeps the dialogue, or null to mix everything down as it is.</summary>
    /// <param name="channels">Channels of the track, if known.</param>
    /// <returns>The filter, or null.</returns>
    public static string? Filter(int? channels) => channels switch
    {
        >= 6 => "pan=mono|c0=FC",
        2 => "dialoguenhance,pan=mono|c0=FC",
        _ => null,
    };

    /// <summary>
    /// The ffmpeg audio filter that keeps what isn't in the middle: in stereo what the two sides don't share, in 5.1 and
    /// 7.1 every speaker but the centre. The voice of a thought, of a ghost, of somebody off to one side is mixed there,
    /// and in the dialogue alone it is lost: measured on a voice only on the left of a stereo mix, nothing of it is left in
    /// the middle.
    /// </summary>
    /// <param name="channels">Channels of the track, if known.</param>
    /// <returns>The filter, or null when there are no sides.</returns>
    public static string? Sides(int? channels) => channels switch
    {
        >= 6 and <= 8 => "pan=mono|c0=0.35*c0+0.35*c1" + string.Concat(Enumerable.Range(4, channels.Value - 4).Select(c => $"+0.35*c{c}")),
        2 => "pan=mono|c0=0.5*c0-0.5*c1",
        _ => null,
    };

    /// <summary>
    /// Whether the dialogue-only audio is almost silent (a mix with nothing in the centre): then the whole mix is
    /// listened to instead.
    /// </summary>
    /// <param name="energy">Loudness of each tenth of a second (0 to 1), from <see cref="WavAudio.Energy"/>.</param>
    /// <returns>True when hardly anything can be heard.</returns>
    public static bool AlmostSilent(float[] energy)
    {
        if (energy.Length == 0)
        {
            return true;
        }

        var heard = 0;
        foreach (var e in energy)
        {
            if (e > 0.01f)
            {
                heard++;
            }
        }

        return heard < energy.Length * 0.03;
    }
}
