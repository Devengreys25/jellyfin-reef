using Jellyfin.Plugin.Echo.Dossier;
using Jellyfin.Plugin.Echo.Engines;
using Jellyfin.Plugin.Echo.Jobs;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Echo;

/// <summary>Registers Echo's services.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<EngineSetup>();
        serviceCollection.AddSingleton<EchoStore>();
        serviceCollection.AddSingleton<DossierBuilder>();
        serviceCollection.AddSingleton<Pipeline>();
        serviceCollection.AddSingleton<EchoWorker>();
        serviceCollection.AddHostedService(sp => sp.GetRequiredService<EchoWorker>());
        serviceCollection.AddHostedService<Web.ScriptInjectionService>();
    }
}
