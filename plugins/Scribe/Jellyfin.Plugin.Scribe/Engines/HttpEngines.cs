using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>
/// Whisper ASR Webservice (onerahmet/openai-whisper-asr-webservice, the one Bazarr uses), CPU or GPU, on any computer.
/// </summary>
public sealed class AsrWebserviceEngine : ISpeechEngine
{
    private readonly IHttpClientFactory _http;
    private readonly string _url;
    private readonly string _key;

    /// <summary>Initializes a new instance of the <see cref="AsrWebserviceEngine"/> class.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="url">Address, e.g. http://192.168.1.10:9000.</param>
    /// <param name="key">Optional key (sent as a bearer token, for a proxy in front).</param>
    public AsrWebserviceEngine(IHttpClientFactory http, string url, string key)
    {
        _http = http;
        _url = url.Trim().TrimEnd('/');
        _key = key;
    }

    /// <inheritdoc />
    public string AudioFormat => "mp3";

    /// <inheritdoc />
    public string Device => "server";

    /// <inheritdoc />
    public async Task<Transcript> TranscribeAsync(string audioPath, string? language, string prompt, bool toEnglish, IProgress<double>? progress, CancellationToken ct)
    {
        var q = "task=" + (toEnglish ? "translate" : "transcribe") + "&output=json&word_timestamps=true&vad_filter=true&encode=true";
        if (!string.IsNullOrEmpty(language))
        {
            q += "&language=" + Uri.EscapeDataString(language);
        }

        if (!string.IsNullOrWhiteSpace(prompt))
        {
            q += "&initial_prompt=" + Uri.EscapeDataString(prompt);
        }

        using var client = _http.CreateClient("Scribe");
        client.Timeout = TimeSpan.FromHours(2);
        using var form = new MultipartFormDataContent();
        await using var file = File.OpenRead(audioPath);
        var content = new StreamContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(content, "audio_file", Path.GetFileName(audioPath));
        using var req = new HttpRequestMessage(HttpMethod.Post, _url + "/asr?" + q) { Content = form };
        if (!string.IsNullOrWhiteSpace(_key))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key.Trim());
        }

        using var res = await client.SendAsync(req, ct).ConfigureAwait(false);
        var body = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode)
        {
            throw new InvalidOperationException("Whisper ASR Webservice: " + (int)res.StatusCode + " " + Short(body));
        }

        return OpenAiEngine.ParseSegments(body);
    }

    internal static string Short(string s) => s.Length > 200 ? s[..200] : s;
}

/// <summary>Any OpenAI-compatible speech server: Speaches (faster-whisper), LocalAI, Groq, OpenAI.</summary>
public sealed class OpenAiEngine : ISpeechEngine
{
    private readonly IHttpClientFactory _http;
    private readonly string _url;
    private readonly string _key;
    private readonly string _model;

    /// <summary>Initializes a new instance of the <see cref="OpenAiEngine"/> class.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="url">Base address, e.g. http://192.168.1.10:8000/v1 or https://api.openai.com/v1.</param>
    /// <param name="key">API key, if needed.</param>
    /// <param name="model">Model name.</param>
    public OpenAiEngine(IHttpClientFactory http, string url, string key, string model)
    {
        _http = http;
        _url = BaseUrl(url);
        _key = key;
        _model = string.IsNullOrWhiteSpace(model) ? "whisper-1" : model.Trim();
    }

    /// <inheritdoc />
    public string AudioFormat => "mp3";

    /// <inheritdoc />
    public string Device => "server";

    /// <summary>Adds /v1 when the address has no version.</summary>
    /// <param name="url">The address.</param>
    /// <returns>The base address.</returns>
    public static string BaseUrl(string url)
    {
        var u = url.Trim().TrimEnd('/');
        return u.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) || u.Contains("/v1/", StringComparison.OrdinalIgnoreCase) || u.Contains("/openai/", StringComparison.OrdinalIgnoreCase) ? u : u + "/v1";
    }

    /// <inheritdoc />
    public async Task<Transcript> TranscribeAsync(string audioPath, string? language, string prompt, bool toEnglish, IProgress<double>? progress, CancellationToken ct)
    {
        using var client = _http.CreateClient("Scribe");
        client.Timeout = TimeSpan.FromHours(1);
        using var form = new MultipartFormDataContent();
        await using var file = File.OpenRead(audioPath);
        var content = new StreamContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        form.Add(content, "file", Path.GetFileName(audioPath));
        form.Add(new StringContent(_model), "model");
        form.Add(new StringContent("verbose_json"), "response_format");
        if (!toEnglish)
        {
            form.Add(new StringContent("word"), "timestamp_granularities[]");
            form.Add(new StringContent("segment"), "timestamp_granularities[]");
            if (!string.IsNullOrEmpty(language))
            {
                form.Add(new StringContent(language), "language");
            }
        }

        if (!string.IsNullOrWhiteSpace(prompt))
        {
            form.Add(new StringContent(prompt), "prompt");
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, _url + (toEnglish ? "/audio/translations" : "/audio/transcriptions")) { Content = form };
        if (!string.IsNullOrWhiteSpace(_key))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key.Trim());
        }

        using var res = await client.SendAsync(req, ct).ConfigureAwait(false);
        var body = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode)
        {
            throw new InvalidOperationException("Speech server: " + (int)res.StatusCode + " " + AsrWebserviceEngine.Short(body));
        }

        return ParseSegments(body);
    }

    /// <summary>
    /// Reads a verbose JSON answer: top-level "words" (OpenAI), or "words" inside each segment (faster-whisper),
    /// or only segments (spread over their time).
    /// </summary>
    /// <param name="json">The answer.</param>
    /// <returns>The transcript.</returns>
    public static Transcript ParseSegments(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var lang = root.TryGetProperty("language", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null;
        var words = new List<Word>();
        if (root.TryGetProperty("words", out var top) && top.ValueKind == JsonValueKind.Array && top.GetArrayLength() > 0)
        {
            foreach (var w in top.EnumerateArray())
            {
                words.Add(new Word(Num(w, "start"), Num(w, "end"), Str(w, "word"), w.TryGetProperty("probability", out var pr) && pr.ValueKind == JsonValueKind.Number ? pr.GetDouble() : 1));
            }
        }
        else if (root.TryGetProperty("segments", out var segs) && segs.ValueKind == JsonValueKind.Array)
        {
            foreach (var s in segs.EnumerateArray())
            {
                if (s.TryGetProperty("words", out var ws) && ws.ValueKind == JsonValueKind.Array && ws.GetArrayLength() > 0)
                {
                    foreach (var w in ws.EnumerateArray())
                    {
                        words.Add(new Word(Num(w, "start"), Num(w, "end"), Str(w, "word"), w.TryGetProperty("probability", out var pr) && pr.ValueKind == JsonValueKind.Number ? pr.GetDouble() : 1));
                    }
                }
                else
                {
                    words.AddRange(EngineText.Spread(Num(s, "start"), Num(s, "end"), Str(s, "text")));
                }
            }
        }

        words.RemoveAll(w => w.Text.Trim().Length == 0);
        return new Transcript(EngineText.Code(lang), words);
    }

    private static double Num(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0 : 0;

    private static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? v.GetString() ?? string.Empty : string.Empty;
}
