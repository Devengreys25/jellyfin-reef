using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Reef.Shared;

/// <summary>
/// The script a plugin adds to Jellyfin's web interface. This file is compiled into every plugin that needs it (see
/// their .csproj), so each one works on its own.
/// </summary>
/// <param name="Id">What File Transformation knows this change by: never the same in two plugins, and never changed.</param>
/// <param name="Plugin">The plugin's name, for the log.</param>
/// <param name="Path">The script's address, from the server's root ("Scribe/client.js").</param>
/// <param name="Added">What to log once the script is in place.</param>
/// <param name="Missing">What to log when the File Transformation plugin isn't there.</param>
/// <param name="Enabled">Whether to add it now; null for always.</param>
public sealed record WebScript(Guid Id, string Plugin, string Path, string Added, string Missing, Func<bool>? Enabled = null)
{
    /// <summary>Gets the script of this plugin, once registered.</summary>
    internal static WebScript? Current { get; private set; }

    /// <summary>Registers the script, added to the web interface when the server starts.</summary>
    /// <param name="services">The plugin's services.</param>
    public void Register(IServiceCollection services)
    {
        Current = this;
        services.AddHostedService(sp => new WebScriptService(this, sp.GetRequiredService<ILoggerFactory>()));
    }
}

/// <summary>
/// Adds the script to Jellyfin's web interface (browser and the Jellyfin apps for iOS and Android, which show the same
/// interface) through the "File Transformation" plugin, without touching files on disk.
/// </summary>
public sealed class WebScriptService : IHostedService
{
    private readonly WebScript _script;
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="WebScriptService"/> class.</summary>
    /// <param name="script">The script.</param>
    /// <param name="loggers">Loggers.</param>
    public WebScriptService(WebScript script, ILoggerFactory loggers)
    {
        _script = script;
        _logger = loggers.CreateLogger(typeof(WebScriptService).Assembly.GetName().Name + ".WebScript");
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

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private bool TryRegister(bool lastAttempt)
    {
        try
        {
            var register = AssemblyLoadContext.All
                .SelectMany(c => c.Assemblies)
                .FirstOrDefault(a => a.FullName?.Contains(".FileTransformation", StringComparison.Ordinal) ?? false)?
                .GetType("Jellyfin.Plugin.FileTransformation.PluginInterface")?
                .GetMethod("RegisterTransformation");
            if (register is null)
            {
                if (lastAttempt)
                {
                    _logger.LogWarning("{Plugin}: the File Transformation plugin was not found. {Missing}", _script.Plugin, _script.Missing);
                }

                return false;
            }

            var json = JsonSerializer.Serialize(new
            {
                id = _script.Id,
                // File Transformation reads this as a regular expression and tests it against
                // every file of the web interface. Anchored, so only the real index.html matches
                // (unanchored, "index.html" would also match names like "...index-html...js").
                fileNamePattern = "^index\\.html$",
                callbackAssembly = typeof(IndexTransformer).Assembly.FullName,
                callbackClass = typeof(IndexTransformer).FullName,
                callbackMethod = nameof(IndexTransformer.Transform)
            });

            // The method takes a Newtonsoft JObject from the other plugin's load context:
            // build it with that type's own Parse method so no shared reference is needed.
            var payloadType = register.GetParameters()[0].ParameterType;
            var parse = payloadType.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, new[] { typeof(string) });
            register.Invoke(null, new[] { parse?.Invoke(null, new object[] { json }) });
            _logger.LogInformation("{Plugin}: {Added}", _script.Plugin, _script.Added);
            return true;
        }
        catch (Exception ex)
        {
            if (lastAttempt)
            {
                _logger.LogError(ex, "{Plugin}: could not register with the File Transformation plugin", _script.Plugin);
            }

            return false;
        }
    }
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
    /// <summary>Called by File Transformation for index.html.</summary>
    /// <param name="payload">The file.</param>
    /// <returns>The changed file.</returns>
    public static string Transform(TransformationPayload payload)
    {
        var html = payload.Contents ?? string.Empty;
        return WebScript.Current is { } script ? Add(EnsureUtf8(html), script) : html;
    }

    /// <summary>Adds a script's tag at the end of a page, once.</summary>
    /// <param name="html">The page.</param>
    /// <param name="script">The script.</param>
    /// <returns>The page with the tag.</returns>
    public static string Add(string html, WebScript script)
    {
        if (script.Enabled?.Invoke() == false || html.Contains(script.Path, StringComparison.Ordinal))
        {
            return html;
        }

        // Only ever touch a real HTML page: never add anything to a file without </body>.
        var end = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        if (end < 0 || html.IndexOf("<html", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return html;
        }

        var version = typeof(IndexTransformer).Assembly.GetName().Version?.ToString() ?? "1";
        return html.Insert(end, "<script defer src=\"../" + script.Path + "?v=" + version + "\"></script>");
    }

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
}
