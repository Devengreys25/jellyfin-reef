using Jellyfin.Plugin.SeriesRadar.Data;
using Jellyfin.Plugin.SeriesRadar.Radar;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.SeriesRadar;

/// <summary>Registers the plugin's services.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<RadarStore>();
        serviceCollection.AddSingleton<TvMazeClient>();
        serviceCollection.AddSingleton<SeriesReader>();
        serviceCollection.AddSingleton<RadarService>();
        serviceCollection.AddSingleton<RequestService>();
        serviceCollection.AddHostedService<BridgeService>();
        serviceCollection.AddHostedService<Web.ScriptInjectionService>();
        serviceCollection.AddHostedService<Tasks.ScheduleService>();
    }
}
