using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.PopcornMatch.Services;

/// <summary>
/// Adds the Popcorn Match script to Jellyfin's web interface (browser and the
/// Jellyfin apps for iOS and Android, which show the same interface) through
/// the "File Transformation" plugin, without touching files on disk.
/// </summary>
public class ScriptInjectionService : IHostedService
{
    private static readonly Guid TransformationId = Guid.Parse("0b6f3a52-6b1f-4d7e-9a43-3f2a8d51c9e1");
    private readonly ILogger<ScriptInjectionService> _logger;

    /// <summary>Initializes a new instance of the <see cref="ScriptInjectionService"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public ScriptInjectionService(ILogger<ScriptInjectionService> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Other plugins may finish starting after us: try a few times in the background.
        _ = Task.Run(
            async () =>
            {
                foreach (var delay in new[] { 0, 5, 15, 45 })
                {
                    await Task.Delay(TimeSpan.FromSeconds(delay), CancellationToken.None).ConfigureAwait(false);
                    if (TryRegister(delay == 45))
                    {
                        return;
                    }
                }
            },
            CancellationToken.None);

        return Task.CompletedTask;
    }

    private bool TryRegister(bool lastAttempt)
    {
        try
        {
            var ftAssembly = AssemblyLoadContext.All
                .SelectMany(c => c.Assemblies)
                .FirstOrDefault(a => a.FullName?.Contains(".FileTransformation", StringComparison.Ordinal) ?? false);

            var register = ftAssembly?
                .GetType("Jellyfin.Plugin.FileTransformation.PluginInterface")?
                .GetMethod("RegisterTransformation");

            if (register is null)
            {
                if (lastAttempt)
                {
                    _logger.LogWarning(
                        "Popcorn Match: the File Transformation plugin was not found. Install it, or load /PopcornMatch/client.js with the JavaScript Injector plugin (see the Popcorn Match settings page).");
                }

                return false;
            }

            var json = JsonSerializer.Serialize(new
            {
                id = TransformationId,
                // File Transformation reads this as a regular expression and tests it against
                // every file of the web interface. Anchored, so only the real index.html matches
                // (unanchored, "index.html" would also match names like "...index-html...js").
                fileNamePattern = "^index\\.html$",
                callbackAssembly = GetType().Assembly.FullName,
                callbackClass = typeof(IndexTransformer).FullName,
                callbackMethod = nameof(IndexTransformer.Transform)
            });

            // The method takes a Newtonsoft JObject from the other plugin's load context:
            // build it with that type's own Parse method so no shared reference is needed.
            var payloadType = register.GetParameters()[0].ParameterType;
            var parse = payloadType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, new[] { typeof(string) });
            var payload = parse?.Invoke(null, new object[] { json });
            register.Invoke(null, new[] { payload });

            _logger.LogInformation("Popcorn Match: script added to the web interface");
            return true;
        }
        catch (Exception ex)
        {
            if (lastAttempt)
            {
                _logger.LogError(ex, "Popcorn Match: could not register with the File Transformation plugin");
            }

            return false;
        }
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>What File Transformation passes to the callback.</summary>
public class TransformationPayload
{
    /// <summary>Gets or sets the current file contents.</summary>
    public string Contents { get; set; } = string.Empty;
}

/// <summary>Adds the script tag to index.html.</summary>
public static class IndexTransformer
{
    private static readonly string Tag = "<script defer src=\"../PopcornMatch/client.js?v="
        + (typeof(IndexTransformer).Assembly.GetName().Version?.ToString() ?? "1")
        + "\"></script>";

    /// <summary>
    /// Makes sure the page says it is UTF-8 as the very first thing in its head. When a page is served changed and
    /// the browser can't tell its encoding, an Italian browser falls back to Windows-1252 and reads the web client's
    /// scripts that way too: the icons (private-use characters) then show as "î€·".
    /// </summary>
    /// <param name="html">The page.</param>
    /// <returns>The page with the declaration first in its head.</returns>
    public static string EnsureUtf8(string html)
    {
        var head = Regex.Match(html, "<head(\\s[^>]*)?>", RegexOptions.IgnoreCase);
        if (!head.Success)
        {
            return html;
        }

        var after = head.Index + head.Length;
        var next = html.Substring(after, Math.Min(120, html.Length - after));
        if (Regex.IsMatch(next, "^\\s*<meta\\s+charset=[\"']?utf-8", RegexOptions.IgnoreCase))
        {
            return html;
        }

        return html.Insert(after, "<meta charset=\"utf-8\">");
    }

    /// <summary>Called by File Transformation for index.html.</summary>
    /// <param name="payload">The file.</param>
    /// <returns>The changed file.</returns>
    public static string Transform(TransformationPayload payload)
    {
        var html = EnsureUtf8(payload.Contents ?? string.Empty);
        if (Plugin.Instance?.Configuration.EnableInterface == false)
        {
            return html;
        }

        if (html.Contains("PopcornMatch/client.js", StringComparison.Ordinal))
        {
            return html;
        }

        // Only ever touch a real HTML page: never add anything to a file without </body>.
        var end = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        if (end < 0 || html.IndexOf("<html", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return html;
        }

        return html.Insert(end, Tag);
    }
}
