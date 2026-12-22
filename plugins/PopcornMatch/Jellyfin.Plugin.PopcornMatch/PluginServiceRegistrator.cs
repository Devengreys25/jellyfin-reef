using Jellyfin.Plugin.PopcornMatch.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.PopcornMatch;

/// <summary>
/// Registers the plugin's services with the server.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<SessionStore>();
        serviceCollection.AddSingleton<CardBuilder>();
        serviceCollection.AddSingleton<WatchLaterService>();
        serviceCollection.AddSingleton<CollectionService>();
        serviceCollection.AddHostedService<ScriptInjectionService>();
    }
}
