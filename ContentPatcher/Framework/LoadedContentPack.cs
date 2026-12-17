using ContentPatcher.Framework.ConfigModels;
using Pathoschild.Stardew.Common.Utilities;

namespace ContentPatcher.Framework;

/// <summary>A loaded content pack.</summary>
internal class LoadedContentPack : RawContentPack
{
    /*********
    ** Accessors
    *********/
    /// <summary>Handles reading, normalizing, and saving the configuration for the content pack.</summary>
    public ConfigFileHandler ConfigFileHandler { get; }

    /// <summary>The content pack's configuration.</summary>
    public InvariantDictionary<ConfigField> Config { get; private set; }


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="contentPack">The raw content pack instance.</param>
    /// <param name="configFileHandler">Handles reading, normalizing, and saving the configuration for the content pack.</param>
    /// <param name="config">The content pack's configuration.</param>
    public LoadedContentPack(RawContentPack contentPack, ConfigFileHandler configFileHandler, InvariantDictionary<ConfigField> config)
        : base(contentPack)
    {
        this.ConfigFileHandler = configFileHandler;
        this.Config = config;
    }

    /// <summary>Reload the content pack's <c>config.json</c> file from the loaded content, and save the normalized file.</summary>
    /// <remarks>This reloads the config schema from the content loaded by <see cref="RawContentPack.TryReloadContent"/> (not from disk directly).</remarks>
    public void ReloadConfig()
    {
        var config = this.ConfigFileHandler.Read(this.ContentPack, this.Content.ConfigSchema, this.Content.Format!);
        this.ConfigFileHandler.Save(this.ContentPack, config);
        this.Config = config;
    }
}
