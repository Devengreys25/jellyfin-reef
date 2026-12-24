using System;
using Jellyfin.Plugin.Scribe.Dossier;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Jobs;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Reef.Shared;

namespace Jellyfin.Plugin.Scribe;

/// <summary>Registers Scribe's services.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    private static readonly WebScript Script = new(
        Guid.Parse("97ff09d6-5cf3-40b3-828f-ee4e9dbbd9e8"),
        "Scribe",
        "Scribe/client.js",
        "subtitle look added to the web player",
        "The subtitle look is not applied in the web player (subtitles still work everywhere).");

    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<EngineSetup>();
        serviceCollection.AddSingleton<ScribeStore>();
        serviceCollection.AddSingleton<DossierBuilder>();
        serviceCollection.AddSingleton<Pipeline>();
        serviceCollection.AddSingleton<JobNews>();
        serviceCollection.AddSingleton<ScribeWorker>();
        serviceCollection.AddHostedService(sp => sp.GetRequiredService<ScribeWorker>());
        serviceCollection.AddHostedService<BridgeService>();
        Script.Register(serviceCollection);
    }
}
