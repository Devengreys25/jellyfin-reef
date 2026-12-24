using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Configuration;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Jobs;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;

namespace Jellyfin.Plugin.Scribe;

/// <summary>
/// What other plugins (Health Check) can ask Scribe without depending on its code: they find this class by name.
/// </summary>
public static class ScribeBridge
{
    /// <summary>Gets the version of these calls.</summary>
    public const int Version = 1;

    private static ScribeWorker? _worker;
    private static EngineSetup? _setup;
    private static ILibraryManager? _library;

    /// <summary>Gets a value indicating whether Scribe can make subtitles now: its engine is there.</summary>
    public static bool Ready
    {
        get
        {
            var c = Plugin.Instance?.Configuration ?? new PluginConfiguration();
            return _setup is { } s && (c.Engine is "asr" or "openai" ? !string.IsNullOrWhiteSpace(c.EngineUrl) : s.State(c) is { Binary: true, Model: true });
        }
    }

    /// <summary>Puts a title in Scribe's queue, as "Make with Scribe" does: only the languages it doesn't have yet.</summary>
    /// <param name="itemId">Film, episode, season or series.</param>
    /// <param name="languages">Language codes, separated by commas.</param>
    /// <param name="by">Who asks, for the history.</param>
    /// <returns>"queued", "not_ready", "not_found" or "no_language".</returns>
    public static string Make(string itemId, string languages, string by)
    {
        if (_worker is not { } worker || !Ready)
        {
            return "not_ready";
        }

        if (!Guid.TryParse(itemId, out var id) || _library?.GetItemById(id) is not { } item)
        {
            return "not_found";
        }

        var langs = languages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(l => Text.Languages.Find(l) is not null).ToList();
        if (langs.Count == 0)
        {
            return "no_language";
        }

        worker.Enqueue(item, false, langs, by, "make");
        return "queued";
    }

    internal static void Attach(ScribeWorker worker, EngineSetup setup, ILibraryManager library)
    {
        _worker = worker;
        _setup = setup;
        _library = library;
    }
}

/// <summary>Connects the bridge when Jellyfin starts.</summary>
public sealed class BridgeService : IHostedService
{
    private readonly ScribeWorker _worker;
    private readonly EngineSetup _setup;
    private readonly ILibraryManager _library;

    /// <summary>Initializes a new instance of the <see cref="BridgeService"/> class.</summary>
    /// <param name="worker">The queue.</param>
    /// <param name="setup">The engine.</param>
    /// <param name="library">Library.</param>
    public BridgeService(ScribeWorker worker, EngineSetup setup, ILibraryManager library)
    {
        _worker = worker;
        _setup = setup;
        _library = library;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        ScribeBridge.Attach(_worker, _setup, _library);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
