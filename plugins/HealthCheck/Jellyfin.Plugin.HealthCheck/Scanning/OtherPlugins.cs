using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>What Series Radar says is missing of a series.</summary>
/// <param name="Known">Whether it is linked to TVmaze and compared, with the same episode numbers.</param>
/// <param name="Ignored">Whether someone chose to ignore it there.</param>
/// <param name="Missing">The missing episodes ("S02: E06–E07"), or empty.</param>
public sealed record RadarSeries(bool Known, bool Ignored, string Missing);

/// <summary>
/// The other plugins of Reef, when they are installed: found by name, never needed. Series Radar knows which episodes
/// have aired; Scribe makes subtitles.
/// </summary>
public class OtherPlugins
{
    private readonly ILogger<OtherPlugins> _logger;

    /// <summary>Initializes a new instance of the <see cref="OtherPlugins"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public OtherPlugins(ILogger<OtherPlugins> logger) => _logger = logger;

    /// <summary>Gets a value indicating whether Scribe is here and can take requests.</summary>
    public bool ScribeReady => Call("Jellyfin.Plugin.Scribe", "Jellyfin.Plugin.Scribe.ScribeBridge", "Ready") is true;

    /// <summary>What Series Radar knows of every series it has.</summary>
    /// <returns>Series id to what it knows; empty without Series Radar.</returns>
    public Dictionary<Guid, RadarSeries> Radar()
    {
        var result = new Dictionary<Guid, RadarSeries>();
        if (Call("Jellyfin.Plugin.SeriesRadar", "Jellyfin.Plugin.SeriesRadar.SeriesRadarBridge", "MissingEpisodes") is not string { Length: > 0 } json)
        {
            return result;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var s in doc.RootElement.GetProperty("Series").EnumerateArray())
            {
                if (Guid.TryParse(s.GetProperty("SeriesId").GetString(), out var id))
                {
                    result[id] = new RadarSeries(s.GetProperty("Known").GetBoolean(), s.GetProperty("Ignored").GetBoolean(), s.GetProperty("Missing").GetString() ?? string.Empty);
                }
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            _logger.LogDebug("Health Check: Series Radar's answer not readable: {Message}", e.Message);
        }

        return result;
    }

    /// <summary>Asks Scribe to make the subtitles of a title.</summary>
    /// <param name="itemId">The title.</param>
    /// <param name="languages">Language codes.</param>
    /// <returns>"queued" when it took it, "missing" without Scribe, or another short answer of its.</returns>
    public string AskScribe(Guid itemId, IEnumerable<string> languages) =>
        Call("Jellyfin.Plugin.Scribe", "Jellyfin.Plugin.Scribe.ScribeBridge", "Make", itemId.ToString("N"), string.Join(',', languages), "Health Check") as string ?? "missing";

    private object? Call(string assembly, string type, string member, params object[] args)
    {
        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == assembly).Reverse())
            {
                if (asm.GetType(type, false) is not { } t)
                {
                    continue;
                }

                if (t.GetProperty(member, BindingFlags.Public | BindingFlags.Static) is { } p)
                {
                    return p.GetValue(null);
                }

                if (t.GetMethod(member, BindingFlags.Public | BindingFlags.Static) is { } m)
                {
                    return m.Invoke(null, args);
                }
            }
        }
        catch (Exception e) when (e is TargetInvocationException or TargetParameterCountException or ArgumentException or MemberAccessException)
        {
            _logger.LogDebug("Health Check: {Plugin} didn't answer: {Message}", assembly, e.GetBaseException().Message);
        }

        return null;
    }
}
