using System;
using System.Collections.Generic;
using System.IO;
using Jellyfin.Plugin.WhatsNext.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.WhatsNext;

/// <summary>
/// What's Next: emails each user the titles in your library they haven't seen yet, picked from what they watch.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public const string PluginGuid = "b4ae6f9e-d438-4dd3-8150-4de92132b06d";

    /// <summary>Settings file of the versions published as "Newsletter settimanale" (same plugin GUID).</summary>
    private const string LegacyConfigFile = "Jellyfin.Plugin.WatchNewsletter.xml";

    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
        MigrateLegacyConfiguration(applicationPaths);
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "What's Next";

    public override Guid Id => Guid.Parse(PluginGuid);

    public override string Description =>
        "Emails each user the titles in your library they haven't seen yet, picked from what they watch.";

    public IEnumerable<PluginPageInfo> GetPages()
    {
        var ns = GetType().Namespace;
        return
        [
            new PluginPageInfo { Name = "whatsnext", EmbeddedResourcePath = ns + ".Web.config.html" },
            new PluginPageInfo { Name = "whatsnextjs", EmbeddedResourcePath = ns + ".Web.config.js" },
        ];
    }

    /// <summary>
    /// Brings over the settings of the old "Newsletter settimanale" plugin, which was Italian-only:
    /// its emails stay in Italian.
    /// </summary>
    private void MigrateLegacyConfiguration(IApplicationPaths paths)
    {
        try
        {
            var legacy = Path.Combine(paths.PluginConfigurationsPath, LegacyConfigFile);
            if (File.Exists(ConfigurationFilePath) || !File.Exists(legacy))
            {
                return;
            }

            File.Copy(legacy, ConfigurationFilePath);
            Configuration.EmailLanguage = "it";
            SaveConfiguration();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nothing to do: the plugin starts with default settings.
        }
    }
}
