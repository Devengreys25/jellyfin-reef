using System;
using Jellyfin.Plugin.HealthCheck.Data;
using Jellyfin.Plugin.HealthCheck.Notifications;
using Jellyfin.Plugin.HealthCheck.Scanning;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Reef.Shared;

namespace Jellyfin.Plugin.HealthCheck;

/// <summary>Registers the plugin's services.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    private static readonly WebScript Script = new(
        Guid.Parse("7c2e91d4-5a83-4b6f-8e1d-2f9a6c3b4d70"),
        "Health Check",
        "HealthCheck/client.js",
        "menu entry added to the web interface",
        "There is no side-menu entry for enabled profiles; they can open /HealthCheck/Page directly.");

    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<HealthStore>();
        serviceCollection.AddSingleton<OtherPlugins>();
        serviceCollection.AddSingleton<Playing>();
        serviceCollection.AddSingleton<ToolRunner>();
        serviceCollection.AddSingleton<QuickChecker>();
        serviceCollection.AddSingleton<DeepChecker>();
        serviceCollection.AddSingleton<LibraryWalker>();
        serviceCollection.AddSingleton<WebhookNotifier>();
        serviceCollection.AddSingleton<ScanCoordinator>();
        serviceCollection.AddSingleton<LanguageFixer>();
        serviceCollection.AddSingleton<LibraryAnalyzer>();
        serviceCollection.AddSingleton<FileVerifier>();
        serviceCollection.AddSingleton<FileFixer>();
        serviceCollection.AddSingleton<JobRunner>();
        Script.Register(serviceCollection);
        serviceCollection.AddHostedService<Tasks.ScheduleService>();
    }
}
