using System;
using Jellyfin.Plugin.PopcornMatch.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Reef.Shared;

namespace Jellyfin.Plugin.PopcornMatch;

/// <summary>
/// Registers the plugin's services with the server.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    private static readonly WebScript Script = new(
        Guid.Parse("0b6f3a52-6b1f-4d7e-9a43-3f2a8d51c9e1"),
        "Popcorn Match",
        "PopcornMatch/client.js",
        "script added to the web interface",
        "Install it, or load /PopcornMatch/client.js with the JavaScript Injector plugin (see the Popcorn Match settings page).",
        () => Plugin.Instance?.Configuration.EnableInterface != false);

    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<SessionStore>();
        serviceCollection.AddSingleton<CardBuilder>();
        serviceCollection.AddSingleton<WatchLaterService>();
        serviceCollection.AddSingleton<CollectionService>();
        DeletedUsers.Register(serviceCollection, users =>
        {
            TasteLog.KeepOnly(users);
            EveningLog.KeepOnly(users);
        });
        Script.Register(serviceCollection);
    }
}
