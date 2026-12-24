using Jellyfin.Plugin.WhatsNext.Newsletter;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Reef.Shared;

namespace Jellyfin.Plugin.WhatsNext;

/// <summary>Registers the plugin services.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<NewsletterService>();
        serviceCollection.AddHostedService<SendScheduler>();
        DeletedUsers.Register(serviceCollection, NewsletterService.KeepOnly);
    }
}
