using System;
using Jellyfin.Plugin.SeriesRadar.Data;
using Jellyfin.Plugin.SeriesRadar.Radar;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Reef.Shared;

namespace Jellyfin.Plugin.SeriesRadar;

/// <summary>Registers the plugin's services.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    private static readonly WebScript Script = new(
        Guid.Parse("82bd94d6-5828-4819-9d48-c7dd201b549c"),
        "Series Radar",
        "SeriesRadar/client.js",
        "menu entry added to the web interface",
        "There is no side-menu entry for enabled profiles; they can open /SeriesRadar/Page directly.");

    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<RadarStore>();
        serviceCollection.AddSingleton<TvMazeClient>();
        serviceCollection.AddSingleton<SeriesReader>();
        serviceCollection.AddSingleton<RadarService>();
        serviceCollection.AddSingleton<RequestService>();
        serviceCollection.AddSingleton<RadarNews>();
        serviceCollection.AddHostedService<LibraryEvents>();
        serviceCollection.AddHostedService<BridgeService>();
        Script.Register(serviceCollection);
        serviceCollection.AddHostedService<Tasks.ScheduleService>();
    }
}
