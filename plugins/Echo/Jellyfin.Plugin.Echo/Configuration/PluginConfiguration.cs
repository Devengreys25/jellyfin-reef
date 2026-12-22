using System;
using Jellyfin.Plugin.Echo.Text;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Echo.Configuration;

/// <summary>Echo's settings.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets the language of the settings page: auto, it or en.</summary>
    public string Language { get; set; } = "auto";

    // ---- speech engine

    /// <summary>
    /// Gets or sets the speech engine: "bundled" (whisper.cpp downloaded by Echo), "local" (whisper.cpp already
    /// installed), "asr" (Whisper ASR Webservice) or "openai" (any OpenAI-compatible server: Speaches, LocalAI, Groq, OpenAI).
    /// </summary>
    public string Engine { get; set; } = "bundled";

    /// <summary>Gets or sets the whisper.cpp model: tiny, base, small, medium, large-v3-turbo, large-v3 (with -q5_0 etc.).</summary>
    public string Model { get; set; } = "large-v3-turbo-q5_0";

    /// <summary>Gets or sets the path of whisper-cli, for the "local" engine.</summary>
    public string WhisperPath { get; set; } = string.Empty;

    /// <summary>Gets or sets the path of a model file, for the "local" engine (empty: the one Echo downloads).</summary>
    public string ModelPath { get; set; } = string.Empty;

    /// <summary>Gets or sets how many processor threads whisper.cpp uses (0: half of them).</summary>
    public int Threads { get; set; }

    /// <summary>Gets or sets the decoding speed of whisper.cpp: fast, balanced or accurate.</summary>
    public string Speed { get; set; } = "balanced";

    /// <summary>Gets or sets whether Echo uses a graphics card through Vulkan when it finds one: auto or off.</summary>
    public string Gpu { get; set; } = "auto";

    /// <summary>Gets or sets whether subtitles already present in the spoken language are translated instead of listening again.</summary>
    public bool ReuseSubtitles { get; set; } = true;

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

    // ---- names and plot

    /// <summary>Gets or sets a value indicating whether TVmaze is searched for characters (series).</summary>
    public bool UseTvMaze { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether Wikipedia is searched, in the language of the audio.</summary>
    public bool UseWikipedia { get; set; } = true;

    /// <summary>Gets or sets an optional TMDB API key (v3) for the full cast of films and episodes.</summary>
    public string TmdbKey { get; set; } = string.Empty;

    // ---- when

    /// <summary>Gets or sets a value indicating whether Echo works by itself on the schedule.</summary>
    public bool Automatic { get; set; } = true;

    /// <summary>Gets or sets the hour automatic work starts (0-23).</summary>
    public int FromHour { get; set; } = 1;

    /// <summary>Gets or sets the hour automatic work stops (0-23).</summary>
    public int ToHour { get; set; } = 7;

    /// <summary>Gets or sets the most titles per night (0: no limit).</summary>
    public int MaxPerNight { get; set; } = 10;

    /// <summary>Gets or sets which titles: recent (added in the last <see cref="RecentDays"/> days) or all.</summary>
    public string Scope { get; set; } = "recent";

    /// <summary>Gets or sets how many days count as recent.</summary>
    public int RecentDays { get; set; } = 30;

    /// <summary>Gets or sets the libraries to leave out (ids).</summary>
    public string[] ExcludedLibraries { get; set; } = Array.Empty<string>();

    // ---- look

    /// <summary>Gets or sets the look preset: netflix, cinema, large, contrast, custom or off.</summary>
    public string StylePreset { get; set; } = "netflix";

    /// <summary>Gets or sets the custom look.</summary>
    public SubtitleStyle Style { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether the look is applied in the web player (browser, desktop apps).</summary>
    public bool StyleWeb { get; set; } = true;
}
