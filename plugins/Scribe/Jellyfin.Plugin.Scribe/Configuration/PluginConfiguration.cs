using System;
using Jellyfin.Plugin.Scribe.Text;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Scribe.Configuration;

/// <summary>Scribe's settings.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets the language of the settings page: auto, it or en.</summary>
    public string Language { get; set; } = "auto";

    // ---- speech engine

    /// <summary>
    /// Gets or sets the speech engine: "bundled" (whisper.cpp downloaded by Scribe), "local" (whisper.cpp already
    /// installed), "asr" (Whisper ASR Webservice) or "openai" (any OpenAI-compatible server: Speaches, LocalAI, Groq, OpenAI).
    /// </summary>
    public string Engine { get; set; } = "bundled";

    /// <summary>Gets or sets the whisper.cpp model: tiny, base, small, medium, large-v3-turbo, large-v3 (with -q5_0 etc.).</summary>
    public string Model { get; set; } = "large-v3-turbo-q5_0";

    /// <summary>Gets or sets the path of whisper-cli, for the "local" engine.</summary>
    public string WhisperPath { get; set; } = string.Empty;

    /// <summary>Gets or sets the path of a model file, for the "local" engine (empty: the one Scribe downloads).</summary>
    public string ModelPath { get; set; } = string.Empty;

    /// <summary>Gets or sets how many processor threads whisper.cpp uses (0: half of them).</summary>
    public int Threads { get; set; }

    /// <summary>Gets or sets the decoding speed of whisper.cpp: fast, balanced or accurate.</summary>
    public string Speed { get; set; } = "balanced";

    /// <summary>Gets or sets who listens: "whisper", "both" (Whisper and Parakeet, compared word by word) or "parakeet" (much faster,
    /// a few more mistakes). Languages Parakeet doesn't know are always Whisper's.</summary>
    public string Ears { get; set; } = "whisper";

    /// <summary>Gets or sets whether Scribe uses a graphics card through Vulkan when it finds one: auto or off.</summary>
    public string Gpu { get; set; } = "auto";

    /// <summary>Gets or sets whether subtitles already present in the spoken language are translated instead of listening again.</summary>
    public bool ReuseSubtitles { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether stretches in another language are marked ("[in French]") instead of written.</summary>
    public bool MarkForeign { get; set; } = true;

    /// <summary>Gets or sets the address of the speech server (asr / openai engines).</summary>
    public string EngineUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the API key of the speech server, if it needs one.</summary>
    public string EngineKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the model name the OpenAI-compatible server expects (e.g. whisper-1, Systran/faster-whisper-large-v3).</summary>
    public string EngineModel { get; set; } = "whisper-1";

    // ---- languages

    /// <summary>Gets or sets the subtitle languages to create (ISO 639-1).</summary>
    public string[] Targets { get; set; } = ["it"];

    /// <summary>Gets or sets the audio languages to prefer, in order (ISO 639-1); empty: the default audio track.</summary>
    public string[] AudioPreference { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets a value indicating whether to listen to the dialogue alone (the centre of a 5.1 mix, the voices of a stereo one).</summary>
    public bool DialogueFocus { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to listen again where nothing was written but there is sound.</summary>
    public bool FillGaps { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether a draft is written after the first listen, to watch with while the rest is done.</summary>
    public bool Draft { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to download subtitles that already exist (with the subtitle
    /// sources installed in Jellyfin) before making them.</summary>
    public bool InternetFirst { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to make a copy in the chosen look (.styled.ass) of subtitles
    /// downloaded or already there, for the apps that don't take the web player's look.</summary>
    public bool StyledCopy { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the copy with the look is put back in time with the film when
    /// its times are clearly shifted (subtitles made for another copy of the film).</summary>
    public bool SyncCopies { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to listen to the original-language track when there is one and a translator is set.</summary>
    public bool PreferOriginal { get; set; }

    /// <summary>Gets or sets a value indicating whether a subtitle is created even when one in that language exists.</summary>
    public bool EvenIfPresent { get; set; }

    /// <summary>Gets or sets a value indicating whether English can be made by the speech engine itself when no translator is set.</summary>
    public bool EnglishFromEngine { get; set; } = true;

    // ---- translation

    /// <summary>Gets or sets the translator: none, deepl, libre or llm (any OpenAI-compatible chat server: Ollama, LM Studio, OpenAI…).</summary>
    public string Translator { get; set; } = "none";

    /// <summary>Gets or sets the translator address (LibreTranslate, LLM server). DeepL needs none.</summary>
    public string TranslatorUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the translator API key.</summary>
    public string TranslatorKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the LLM model name (e.g. llama3.1, gpt-4o-mini).</summary>
    public string TranslatorModel { get; set; } = string.Empty;

    /// <summary>Gets or sets the register: auto, formal or informal.</summary>
    public string Formality { get; set; } = "auto";

    // ---- subtitle rules

    /// <summary>Gets or sets the most characters per line.</summary>
    public int MaxCharsPerLine { get; set; } = 42;

    /// <summary>Gets or sets the most characters per second.</summary>
    public double MaxCps { get; set; } = 17;

    /// <summary>Gets or sets the longest time on screen, in seconds.</summary>
    public double MaxDuration { get; set; } = 7;

    /// <summary>Gets or sets the output: srt (every device), ass (with the look, where supported) or both.</summary>
    public string Format { get; set; } = "srt";

    /// <summary>Gets or sets a value indicating whether to leave out the full stop at the end of each line.</summary>
    public bool DropFinalPeriod { get; set; } = true;

    // ---- names and plot

    /// <summary>Gets or sets a value indicating whether TVmaze is searched for characters (series).</summary>
    public bool UseTvMaze { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether Wikipedia is searched, in the language of the audio.</summary>
    public bool UseWikipedia { get; set; } = true;

    /// <summary>Gets or sets an optional TMDB API key (v3) for the full cast of films and episodes.</summary>
    public string TmdbKey { get; set; } = string.Empty;

    // ---- requests (Scribe works only when someone asks: nothing runs on a schedule)

    /// <summary>Gets or sets a value indicating whether the title page shows a "Subtitles" button to ask for them.</summary>
    public bool ShowButton { get; set; } = true;

    /// <summary>Gets or sets the users (ids) who may ask from the title page, besides administrators.</summary>
    public string[] AllowedUsers { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets a value indicating whether Whisper gets fewer processors while someone watches with transcoding.</summary>
    public bool YieldToPlayback { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether intros and end credits Jellyfin knows about are skipped.</summary>
    public bool SkipIntros { get; set; } = true;

    // ---- notifications

    /// <summary>Gets or sets a value indicating whether to say when subtitles are ready.</summary>
    public bool NotifyDone { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to say when they couldn't be made.</summary>
    public bool NotifyFailed { get; set; } = true;

    /// <summary>Gets or sets the token of the Telegram bot that sends the notifications.</summary>
    public string TelegramBotToken { get; set; } = string.Empty;

    /// <summary>Gets or sets the Telegram chat that gets them.</summary>
    public string TelegramChatId { get; set; } = string.Empty;

    /// <summary>Gets or sets the Discord webhook.</summary>
    public string DiscordWebhook { get; set; } = string.Empty;

    /// <summary>Gets or sets the ntfy server. Empty = ntfy.sh.</summary>
    public string NtfyServer { get; set; } = string.Empty;

    /// <summary>Gets or sets the ntfy topic.</summary>
    public string NtfyTopic { get; set; } = string.Empty;

    /// <summary>Gets or sets the ntfy access token, if the topic is protected.</summary>
    public string NtfyToken { get; set; } = string.Empty;

    // ---- look

    /// <summary>Gets or sets the look preset: netflix, cinema, large, contrast, custom or off.</summary>
    public string StylePreset { get; set; } = "netflix";

    /// <summary>Gets or sets the custom look.</summary>
    public SubtitleStyle Style { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether the look is applied in the web player (browser, desktop apps).</summary>
    public bool StyleWeb { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the word being said lights up, in the subtitles Scribe makes from the sound.</summary>
    public bool HighlightWord { get; set; }

    /// <summary>Gets or sets its colour (#RRGGBB).</summary>
    public string HighlightColor { get; set; } = "#FFD23F";

    /// <summary>Gets or sets what takes the colour: "text" (the word) or "box" (what is behind it).</summary>
    public string HighlightStyle { get; set; } = "text";
}
