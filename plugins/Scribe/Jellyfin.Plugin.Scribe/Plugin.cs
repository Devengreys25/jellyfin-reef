using System;
using System.Collections.Generic;
using System.IO;
using Jellyfin.Plugin.Scribe.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.Scribe;

/// <summary>Scribe: automatic subtitles with Whisper, written like professional ones.</summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>Initializes a new instance of the <see cref="Plugin"/> class.</summary>
    /// <param name="applicationPaths">Application paths.</param>
    /// <param name="xmlSerializer">XML serializer.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;

        // Scribe was called Echo: keep the settings saved under the old name.
        try
        {
            var old = Path.Combine(Path.GetDirectoryName(ConfigurationFilePath) ?? string.Empty, "Jellyfin.Plugin.Echo.xml");
            if (!File.Exists(ConfigurationFilePath) && File.Exists(old))
            {
                File.Copy(old, ConfigurationFilePath);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Gets the running instance.</summary>
    public static Plugin? Instance { get; private set; }

    /// <inheritdoc />
    public override string Name => "Scribe";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("5f4a5630-6733-4461-b0be-19a821c2a6f8");

    /// <inheritdoc />
    public override string Description => "Automatic subtitles with Whisper.";

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
    {
        return new[]
        {
            new PluginPageInfo
            {
                Name = "Scribe",
                EmbeddedResourcePath = GetType().Namespace + ".Configuration.configPage.html",
                EnableInMainMenu = true,
                DisplayName = "Scribe"
            }
        };
    }
}
