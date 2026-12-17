using System;
using System.Linq;
using ContentPatcher.Framework.Conditions;
using ContentPatcher.Framework.ConfigModels;
using ContentPatcher.Framework.Patches;
using Pathoschild.Stardew.Common.Commands;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace ContentPatcher.Framework.Commands.Commands;

/// <summary>A console command which reloads the patches from a given content pack.</summary>
internal class ReloadCommand : BaseCommand
{
    /*********
    ** Fields
    *********/
    /// <summary>Manages content assets for a screen.</summary>
    private readonly Func<ScreenManager> GetScreenManager;

    /// <summary>The loaded content packs.</summary>
    private readonly LoadedContentPack[] ContentPacks;

    /// <summary>A callback which immediately updates the current condition context.</summary>
    private readonly Action UpdateContext;

    /// <summary>Reset a content pack's config menu registration with Generic Mod Config Menu to match its data.</summary>
    private readonly Action<LoadedContentPack> RegisterConfigMenu;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="monitor">Encapsulates monitoring and logging.</param>
    /// <param name="getScreenManager">Manages content assets for a screen.</param>
    /// <param name="contentPacks">The loaded content packs.</param>
    /// <param name="updateContext">A callback which immediately updates the current condition context.</param>
    /// <param name="registerConfigMenu">Reset a content pack's config menu registration with Generic Mod Config Menu to match its data.</param>
    public ReloadCommand(IMonitor monitor, Func<ScreenManager> getScreenManager, LoadedContentPack[] contentPacks, Action updateContext, Action<LoadedContentPack> registerConfigMenu)
        : base(monitor, "reload")
    {
        this.GetScreenManager = getScreenManager;
        this.ContentPacks = contentPacks;
        this.UpdateContext = updateContext;
        this.RegisterConfigMenu = registerConfigMenu;
    }

    /// <inheritdoc />
    public override string GetDescription()
    {
        return
            $"""
            patch reload
               Usage: patch reload "<content pack ID>"
               Reloads the content pack with this mod ID (including its patches, config schema and config.json, dynamic tokens, and aliases). The deprecated {nameof(ContentConfig.CustomLocations)} field isn't reloaded.

               Usage: patch reload "<content pack ID>" "<include file>"
               Reloads patches for the content pack with this mod ID, but only those loaded through an {PatchType.Include} patch with this relative path.
            """;
    }

    /// <inheritdoc />
    public override void Handle(string[] args)
    {
        // get managers
        ScreenManager screenManager = this.GetScreenManager();
        PatchLoader patchLoader = screenManager.PatchLoader;
        PatchManager patchManager = screenManager.PatchManager;

        // get args
        string packId = ArgUtility.Get(args, 0, allowBlank: false);
        string? includePath = ArgUtility.Get(args, 1, allowBlank: false);
        if (packId is null)
        {
            this.Monitor.Log("The 'patch reload' command expects the first argument to be the target content pack's mod ID. See 'patch help' for more info.", LogLevel.Error);
            return;
        }

        // get pack
        LoadedContentPack? pack = this.ContentPacks.SingleOrDefault(p => p.Manifest.UniqueID == packId);
        if (pack == null)
        {
            this.Monitor.Log($"No Content Patcher content pack with the unique ID \"{packId}\".", LogLevel.Error);
            return;
        }

        // get patch
        IncludePatch? includePatch = null;
        if (includePath != null)
        {
            includePath = PathUtilities.NormalizePath(includePath);
            includePatch = patchManager.GetPatches().FirstOrDefault(p => p.FromAsset == includePath) as IncludePatch;

            if (includePatch is null)
            {
                this.Monitor.Log($"There's no {PatchType.Include} patch which reads from the path \"{includePath}\".", LogLevel.Error);
                return;
            }

            if (!includePatch.IsReady || !includePatch.Conditions.All(p => p.IsMatch))
            {
                this.Monitor.Log("The specified patch isn't currently enabled.", LogLevel.Error);
                return;
            }
        }

        // apply
        if (includePatch != null)
        {
            patchLoader.UnloadPatchesLoadedBy(includePatch);
            includePatch.AttemptLoad();
        }
        else
        {
            // reload content
            try
            {
                if (!pack.TryReloadContent(out string? loadContentError))
                {
                    this.Monitor.Log($"Failed to reload content pack '{pack.Manifest.Name}': {loadContentError.TrimEnd('.')}. Its patches weren't changed.", LogLevel.Error);
                    return;
                }
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Failed to reload content pack '{pack.Manifest.Name}'. Its patches weren't changed. Technical details:\n{ex}", LogLevel.Error);
                return;
            }

            // reload config
            try
            {
                pack.ReloadConfig();
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Error reloading configuration for content pack '{pack.ContentPack.Manifest.Name}'. Technical details:\n{ex}", LogLevel.Error);
            }

            // reload config menu
            try
            {
                this.RegisterConfigMenu(pack);
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Error updating the Generic Mod Config Menu options for content pack '{pack.ContentPack.Manifest.Name}'. Technical details:\n{ex}", LogLevel.Error);
            }

            // reload tokens & patches
            patchLoader.UnloadPatchesLoadedBy(pack);
            screenManager.ReloadContentPack(pack);
        }

        // make the changes apply
        this.UpdateContext();

        this.Monitor.Log("Content pack reloaded.", LogLevel.Info);
    }
}
