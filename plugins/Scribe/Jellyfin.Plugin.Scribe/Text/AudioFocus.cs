namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Which part of a film's sound to listen to. In 5.1 and 7.1 mixes the dialogue lives in the centre speaker, music
/// and effects mostly in the others: listening to the centre alone, Whisper hears the voices with far less under them.
/// In stereo ffmpeg's dialogue filter pulls out what both sides share (the voices) into a centre of its own.
/// </summary>
public static class AudioFocus
{
    /// <summary>
    /// Evens out the loudness of speech (ffmpeg's speechnorm): whispers and lines said quietly come up, shouts come
    /// down. Only sound above a small threshold is touched, so the quiet hiss between lines isn't raised.
    /// </summary>
    public const string EvenVoices = "speechnorm=p=0.9:e=6:c=2:t=0.02";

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
