using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Configuration;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Translation;

/// <summary>What a translator knows about the film, to keep names and tone right.</summary>
/// <param name="Title">Title.</param>
/// <param name="Plot">Plot, short.</param>
/// <param name="Terms">Names and invented words to keep as they are.</param>
public sealed record TranslationContext(string Title, string Plot, IReadOnlyList<string> Terms);

/// <summary>Translates subtitle texts.</summary>
public interface ITranslator
{
    /// <summary>Translates the texts, one result per text, in order.</summary>
    /// <param name="texts">The texts (one subtitle each).</param>
    /// <param name="from">Source language (ISO 639-1).</param>
    /// <param name="to">Target language (ISO 639-1).</param>
    /// <param name="context">Title, plot and names.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The translations.</returns>
    Task<List<string>> TranslateAsync(IReadOnlyList<string> texts, string from, string to, TranslationContext context, CancellationToken ct);
}

/// <summary>Creates the translator chosen in the settings.</summary>
public static class TranslatorFactory
{
    /// <summary>The translator, or null when none is set.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="c">Settings.</param>
    /// <returns>The translator.</returns>
    public static ITranslator? Create(IHttpClientFactory http, PluginConfiguration c) => c.Translator switch
    {
        "deepl" when !string.IsNullOrWhiteSpace(c.TranslatorKey) => new DeepLTranslator(http, c.TranslatorKey, c.Formality),
        "libre" when !string.IsNullOrWhiteSpace(c.TranslatorUrl) => new LibreTranslator(http, c.TranslatorUrl, c.TranslatorKey),
        "llm" when !string.IsNullOrWhiteSpace(c.TranslatorUrl) => new LlmTranslator(http, c.TranslatorUrl, c.TranslatorKey, c.TranslatorModel, c.Formality),
        _ => null,
    };
}

/// <summary>DeepL (free or Pro key). Uses the plot as context and the chosen register.</summary>
public sealed class DeepLTranslator : ITranslator
{
    private readonly IHttpClientFactory _http;
    private readonly string _key;
    private readonly string _formality;

    /// <summary>Initializes a new instance of the <see cref="DeepLTranslator"/> class.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="key">API key (free keys end with :fx).</param>
    /// <param name="formality">auto, formal or informal.</param>
    public DeepLTranslator(IHttpClientFactory http, string key, string formality)
    {
        _http = http;
        _key = key.Trim();
        _formality = formality;
    }

    /// <inheritdoc />
    public async Task<List<string>> TranslateAsync(IReadOnlyList<string> texts, string from, string to, TranslationContext context, CancellationToken ct)
    {
        var target = Languages.Find(to)?.DeepL;
        if (string.IsNullOrEmpty(target))
        {
            throw new InvalidOperationException("DeepL doesn't translate into " + to);
        }

        var url = _key.EndsWith(":fx", StringComparison.Ordinal) ? "https://api-free.deepl.com/v2/translate" : "https://api.deepl.com/v2/translate";
        var result = new List<string>();
        using var client = _http.CreateClient("Scribe");
        for (var i = 0; i < texts.Count; i += 40)
        {
            var batch = texts.Skip(i).Take(40).ToList();
            var body = new Dictionary<string, object>
            {
                ["text"] = batch,
                ["source_lang"] = from.ToUpperInvariant(),
                ["target_lang"] = target,
                ["preserve_formatting"] = true,
                ["context"] = (context.Title + ". " + context.Plot + " " + string.Join(", ", context.Terms.Take(40))).Trim(),
            };
            if (_formality is "formal" or "informal")
            {
                body["formality"] = _formality == "formal" ? "prefer_more" : "prefer_less";
            }

            using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
            req.Headers.Authorization = new AuthenticationHeaderValue("DeepL-Auth-Key", _key);
            using var res = await client.SendAsync(req, ct).ConfigureAwait(false);
            var json = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                throw new InvalidOperationException("DeepL: " + (int)res.StatusCode + " " + Short(json));
            }

            using var doc = JsonDocument.Parse(json);
            result.AddRange(doc.RootElement.GetProperty("translations").EnumerateArray().Select(t => t.GetProperty("text").GetString() ?? string.Empty));
        }

        return result;
    }

    internal static string Short(string s) => s.Length > 200 ? s[..200] : s;
}

/// <summary>LibreTranslate (self-hosted, free).</summary>
public sealed class LibreTranslator : ITranslator
{
    private readonly IHttpClientFactory _http;
    private readonly string _url;
    private readonly string _key;

    /// <summary>Initializes a new instance of the <see cref="LibreTranslator"/> class.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="url">Address, e.g. http://192.168.1.10:5000.</param>
    /// <param name="key">API key, if the server needs one.</param>
    public LibreTranslator(IHttpClientFactory http, string url, string key)
    {
        _http = http;
        _url = url.Trim().TrimEnd('/');
        _key = key;
    }

    /// <inheritdoc />
    public async Task<List<string>> TranslateAsync(IReadOnlyList<string> texts, string from, string to, TranslationContext context, CancellationToken ct)
    {
        var result = new List<string>();
        using var client = _http.CreateClient("Scribe");
        for (var i = 0; i < texts.Count; i += 50)
        {
            var batch = texts.Skip(i).Take(50).ToList();
            var body = new Dictionary<string, object> { ["q"] = batch, ["source"] = from, ["target"] = to == "no" ? "nb" : to, ["format"] = "text" };
            if (!string.IsNullOrWhiteSpace(_key))
            {
                body["api_key"] = _key.Trim();
            }

            using var res = await client.PostAsync(_url + "/translate", new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"), ct).ConfigureAwait(false);
            var json = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                throw new InvalidOperationException("LibreTranslate: " + (int)res.StatusCode + " " + DeepLTranslator.Short(json));
            }

            using var doc = JsonDocument.Parse(json);
            var t = doc.RootElement.GetProperty("translatedText");
            result.AddRange(t.ValueKind == JsonValueKind.Array ? t.EnumerateArray().Select(x => x.GetString() ?? string.Empty) : [t.GetString() ?? string.Empty]);
        }

        return result;
    }
}

/// <summary>
/// A language model on any OpenAI-compatible chat server (Ollama, LM Studio, LocalAI, OpenAI…). Translates a scene at a
/// time, sees the lines before, keeps the names of the glossary and one register (tu/Lei, du/Sie…) for each pair of people.
/// </summary>
public sealed class LlmTranslator : ITranslator
{
    private readonly IHttpClientFactory _http;
    private readonly string _url;
    private readonly string _key;
    private readonly string _model;
    private readonly string _formality;

    /// <summary>Initializes a new instance of the <see cref="LlmTranslator"/> class.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="url">Base address, e.g. http://192.168.1.10:11434/v1.</param>
    /// <param name="key">API key, if needed.</param>
    /// <param name="model">Model name.</param>
    /// <param name="formality">auto, formal or informal.</param>
    public LlmTranslator(IHttpClientFactory http, string url, string key, string model, string formality)
    {
        _http = http;
        _url = Engines.OpenAiEngine.BaseUrl(url);
        _key = key;
        _model = string.IsNullOrWhiteSpace(model) ? "llama3.1" : model.Trim();
        _formality = formality;
    }

    /// <inheritdoc />
    public async Task<List<string>> TranslateAsync(IReadOnlyList<string> texts, string from, string to, TranslationContext context, CancellationToken ct)
    {
        var result = new List<string>();
        for (var i = 0; i < texts.Count; i += 30)
        {
            var batch = texts.Skip(i).Take(30).ToList();
            var before = texts.Skip(Math.Max(0, i - 6)).Take(Math.Min(6, i)).ToList();
            var done = await TryBatchAsync(batch, before, from, to, context, ct).ConfigureAwait(false);
            if (done is null)
            {
                // The model didn't keep the count: go line by line.
                done = new List<string>();
                foreach (var one in batch)
                {
                    done.AddRange(await TryBatchAsync([one], before, from, to, context, ct).ConfigureAwait(false) ?? [one]);
                }
            }

            result.AddRange(done);
        }

        return result;
    }

    private async Task<List<string>?> TryBatchAsync(List<string> lines, List<string> before, string from, string to, TranslationContext context, CancellationToken ct)
    {
        var fromName = Languages.Find(from)?.NameEn ?? from;
        var toName = Languages.Find(to)?.NameEn ?? to;
        var register = _formality switch
        {
            "formal" => "Prefer the formal register.",
            "informal" => "Prefer the informal register.",
            _ => "Choose formal or informal address from the relationship between the characters, and keep it consistent.",
        };
        var system = "You translate film and TV subtitles from " + fromName + " into " + toName + ". "
            + "Translate meaning, tone and idioms naturally, as a professional subtitler would: short, easy to read, no explanations. "
            + register + " Keep these names and terms exactly as written: " + string.Join(", ", context.Terms.Take(60)) + ". "
            + "Answer only with a JSON array of strings, one translation for each input line, in the same order and the same number of items.";
        var user = new StringBuilder();
        user.Append("Title: ").Append(context.Title).Append('\n');
        if (!string.IsNullOrWhiteSpace(context.Plot))
        {
            user.Append("Plot: ").Append(context.Plot).Append('\n');
        }

        if (before.Count > 0)
        {
            user.Append("Previous lines (do not translate): ").Append(JsonSerializer.Serialize(before)).Append('\n');
        }

        user.Append("Lines: ").Append(JsonSerializer.Serialize(lines));
        var body = new
        {
            model = _model,
            temperature = 0.2,
            messages = new object[] { new { role = "system", content = system }, new { role = "user", content = user.ToString() } },
        };
        using var client = _http.CreateClient("Scribe");
        client.Timeout = TimeSpan.FromMinutes(10);
        using var req = new HttpRequestMessage(HttpMethod.Post, _url + "/chat/completions") { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
        if (!string.IsNullOrWhiteSpace(_key))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key.Trim());
        }

        using var res = await client.SendAsync(req, ct).ConfigureAwait(false);
        var json = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode)
        {
            throw new InvalidOperationException("Language model: " + (int)res.StatusCode + " " + DeepLTranslator.Short(json));
        }

        using var doc = JsonDocument.Parse(json);
        var text = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
        var start = text.IndexOf('[', StringComparison.Ordinal);
        var end = text.LastIndexOf(']');
        if (start < 0 || end <= start)
        {
            return null;
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(text[start..(end + 1)]);
            return list is not null && list.Count == lines.Count ? list : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
