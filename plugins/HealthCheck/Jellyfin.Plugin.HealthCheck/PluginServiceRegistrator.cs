using Jellyfin.Plugin.HealthCheck.Data;
using Jellyfin.Plugin.HealthCheck.Notifications;
using Jellyfin.Plugin.HealthCheck.Scanning;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.HealthCheck;

/// <summary>Registers the plugin's services.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<HealthStore>();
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
        serviceCollection.AddHostedService<Web.ScriptInjectionService>();
        serviceCollection.AddHostedService<Tasks.ScheduleService>();
    }
}
