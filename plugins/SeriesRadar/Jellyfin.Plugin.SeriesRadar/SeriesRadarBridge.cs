using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SeriesRadar.Data;
using Jellyfin.Plugin.SeriesRadar.Radar;
using Microsoft.Extensions.Hosting;

namespace Jellyfin.Plugin.SeriesRadar;

/// <summary>
/// What other plugins (What's Next, Health Check) can read from Series Radar, without depending on its code: they find
/// this class by name and call <see cref="Digest"/> or <see cref="MissingEpisodes"/>, which answer in JSON.
/// </summary>
public static class SeriesRadarBridge
{
    /// <summary>Gets the version of the answer's format.</summary>
    public const int Version = 1;

    private static RadarStore? _store;

    /// <summary>Gets a value indicating whether the radar is ready.</summary>
    public static bool Ready => _store is not null;

    /// <summary>
    /// The followed series' dates around today, as JSON:
    /// <c>{"Version":1,"LastRun":"…","Events":[{"Date","SeriesId","Name","Season","Episode","Title","Kind","State","Network","NetworkKind"}]}</c>.
    /// Kind is episode, premiere or season; State is have, missing, new or future.
    /// </summary>
    /// <param name="pastDays">Days back.</param>
    /// <param name="nextDays">Days ahead.</param>
    /// <returns>The JSON, or an empty string if the radar is not ready.</returns>
    public static string Digest(int pastDays, int nextDays)
    {
        if (_store is not { } store)
        {
            return string.Empty;
        }

        var events = RadarEvents.Build(store, Math.Max(1, nextDays), Math.Max(0, pastDays));
        return JsonSerializer.Serialize(new { Version, LastRun = store.GetMeta("last_run"), Events = events });
    }

    /// <summary>
    /// What is missing of every series, as JSON: <c>{"Version":1,"Series":[{"SeriesId","Known","Ignored","Missing"}]}</c>.
    /// Known is false when the series isn't on TVmaze, or is numbered so differently that the comparison isn't sound.
    /// </summary>
    /// <returns>The JSON, or an empty string if the radar is not ready.</returns>
    public static string MissingEpisodes()
    {
        if (_store is not { } store)
        {
            return string.Empty;
        }

        return JsonSerializer.Serialize(new
        {
            Version,
            Series = store.All().Select(s =>
            {
                var a = RadarService.Read(s);
                return new { s.SeriesId, Known = a is { OddNumbers: 0 } && RadarService.Followed(s), Ignored = s.Follow == 0, Missing = a?.Missing ?? string.Empty };
            }).ToList(),
        });
    }

    internal static void Attach(RadarStore store) => _store = store;
}

/// <summary>Connects the bridge to the radar when Jellyfin starts.</summary>
public sealed class BridgeService : IHostedService
{
    private readonly RadarStore _store;

    /// <summary>Initializes a new instance of the <see cref="BridgeService"/> class.</summary>
    /// <param name="store">The store.</param>
    public BridgeService(RadarStore store) => _store = store;

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        SeriesRadarBridge.Attach(_store);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
