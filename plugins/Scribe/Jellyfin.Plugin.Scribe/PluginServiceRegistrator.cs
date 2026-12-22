using Jellyfin.Plugin.Scribe.Dossier;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Jobs;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Scribe;

/// <summary>Registers Scribe's services.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<EngineSetup>();
        serviceCollection.AddSingleton<ScribeStore>();
        serviceCollection.AddSingleton<DossierBuilder>();
        serviceCollection.AddSingleton<Pipeline>();
        serviceCollection.AddSingleton<ScribeWorker>();
        serviceCollection.AddHostedService(sp => sp.GetRequiredService<ScribeWorker>());
        serviceCollection.AddHostedService<Web.ScriptInjectionService>();
    }
}
