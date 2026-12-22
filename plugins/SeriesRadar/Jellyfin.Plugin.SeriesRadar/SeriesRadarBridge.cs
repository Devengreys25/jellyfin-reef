using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SeriesRadar.Data;
using Jellyfin.Plugin.SeriesRadar.Radar;
using Microsoft.Extensions.Hosting;

namespace Jellyfin.Plugin.SeriesRadar;

/// <summary>
/// What other plugins (What's Next) can read from Series Radar, without depending on its code: they find this class
/// by name and call <see cref="Digest"/>, which answers in JSON.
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
