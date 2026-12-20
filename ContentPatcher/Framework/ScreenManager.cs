using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using ContentPatcher.Framework.Conditions;
using ContentPatcher.Framework.ConfigModels;
using ContentPatcher.Framework.Locations;
using ContentPatcher.Framework.Tokens;
using ContentPatcher.Framework.Tokens.ValueProviders;
using ContentPatcher.Framework.Validators;
using Pathoschild.Stardew.Common.Integrations.Profiler;
using Pathoschild.Stardew.Common.Utilities;
using StardewModdingAPI;
using StardewModdingAPI.Enums;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Extensions;

namespace ContentPatcher.Framework;

/// <summary>Manages the content assets for a screen.</summary>
/// <remarks>There's only one instance in single-player, but multiple instances in split-screen mode.</remarks>
internal class ScreenManager
{
    /*********
    ** Fields
    *********/
    /// <summary>The public SMAPI APIs.</summary>
    private readonly IModHelper Helper;

    /// <summary>Encapsulates monitoring and logging.</summary>
    private readonly IMonitor Monitor;

    /// <summary>The content packs whose configuration changed.</summary>
    private readonly HashSet<LoadedContentPack> QueuedForConfigUpdates = [];

    /// <summary>Whether the next tick is the first one for the current screen.</summary>
    private bool IsFirstTick = true;


    /*********
    ** Accessors
    *********/
    /// <summary>Handles loading and unloading patches.</summary>
    public PatchLoader PatchLoader { get; }

    /// <summary>Manages the available contextual tokens.</summary>
    public TokenManager TokenManager { get; }

    /// <summary>Manages loaded patches.</summary>
    public PatchManager PatchManager { get; }

    /// <summary>Handles loading custom location data and adding it to the game.</summary>
    public CustomLocationManager CustomLocationManager { get; }

    /// <summary>Whether <see cref="Initialize"/> has been called for this instance.</summary>
    public bool IsInitialized { get; private set; }

    /// <summary>The installed mod IDs.</summary>
    private IInvariantSet InstalledMods;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="helper">The public SMAPI APIs.</param>
    /// <param name="monitor">Encapsulates monitoring and logging.</param>
    /// <param name="installedMods">The installed mod IDs.</param>
    /// <param name="modTokens">The custom tokens provided by mods.</param>
    /// <param name="assetValidators">Handle special validation logic on loaded or edited assets.</param>
    /// <param name="profiler">The integration with the Profiler mod.</param>
    public ScreenManager(IModHelper helper, IMonitor monitor, IInvariantSet installedMods, ModProvidedToken[] modTokens, IAssetValidator[] assetValidators, ProfilerIntegration profiler)
    {
        this.Helper = helper;
        this.Monitor = monitor;
        this.InstalledMods = installedMods;
        this.TokenManager = new TokenManager(helper.GameContent, installedMods, modTokens);
        this.PatchManager = new PatchManager(this.Monitor, this.TokenManager, assetValidators, profiler);
        this.PatchLoader = new PatchLoader(this.PatchManager, this.TokenManager, this.Monitor, installedMods, helper.GameContent.ParseAssetName);
        this.CustomLocationManager = new CustomLocationManager(this.Monitor, helper.GameContent);
    }

    /// <summary>Initialize the mod and content packs.</summary>
    /// <param name="contentPacks">The content packs to load.</param>
    /// <param name="installedMods">The installed mod IDs.</param>
    public void Initialize(LoadedContentPack[] contentPacks, IInvariantSet installedMods)
    {
        if (this.IsInitialized)
            this.Monitor.Log($"{nameof(ScreenManager)}.{nameof(this.Initialize)} was called more than once for screen {Context.ScreenId}.", LogLevel.Error);

        this.IsInitialized = true;

        // set initial context before loading any custom mod tokens
        this.UpdateContext(ContextUpdateType.All);

        // load context
        this.LoadContentPacks(contentPacks, installedMods, loadCustomLocations: true);

        // set initial context once patches + dynamic tokens + custom tokens are loaded
        this.UpdateContext(ContextUpdateType.All);
        this.CustomLocationManager.OnScreenInitialized();
    }

    /// <inheritdoc cref="IContentEvents.AssetRequested" />
    public void OnAssetRequested(AssetRequestedEventArgs e)
    {
        bool ignoreLoads = this.CustomLocationManager.OnAssetRequested(e);
        this.PatchManager.OnAssetRequested(e, ignoreLoads);
    }

    /// <summary>Raised when the low-level stage in the game's loading process has changed. This is an advanced event for mods which need to run code at specific points in the loading process. The available stages or when they happen might change without warning in future versions (e.g. due to changes in the game's load process), so mods using this event are more likely to break or have bugs.</summary>
    /// <param name="oldStage">The previous load stage.</param>
    /// <param name="newStage">The new load stage.</param>
    public void OnLoadStageChanged(LoadStage oldStage, LoadStage newStage)
    {
        // add locations
        if (newStage is LoadStage.CreatedInitialLocations or LoadStage.SaveAddedLocations)
            this.CustomLocationManager.AddTmxlLocations(saveLocations: SaveGame.loaded?.locations, gameLocations: Game1.locations);

        // update context
        switch (newStage)
        {
            case LoadStage.SaveParsed:
            case LoadStage.SaveLoadedBasicInfo or LoadStage.CreatedBasicInfo:
                this.Monitor.VerboseLog($"Updating context: load stage changed to {newStage}.");

                this.TokenManager.IsSaveParsed = true;
                this.TokenManager.IsSaveBasicInfoLoaded = newStage != LoadStage.SaveParsed;

                this.UpdateContext(ContextUpdateType.All);
                break;

            case LoadStage.Preloaded:
            case LoadStage.Loaded:
                this.Monitor.VerboseLog($"Updating context: load stage changed to {newStage}.");

                if (!this.TokenManager.IsSaveLoaded)
                {
                    this.TokenManager.IsSaveParsed = true;
                    this.TokenManager.IsSaveBasicInfoLoaded = true;
                    this.TokenManager.IsSaveLoaded = true;

                    this.UpdateContext(ContextUpdateType.All);
                }
                break;

            case LoadStage.None:
            case LoadStage.ReturningToTitle:
                this.Monitor.VerboseLog($"Updating context: load stage changed to {newStage}.");

                this.TokenManager.IsSaveParsed = false;
                this.TokenManager.IsSaveBasicInfoLoaded = false;
                this.TokenManager.IsSaveLoaded = false;

                this.UpdateContext(ContextUpdateType.All);
                break;
        }
    }

    /// <summary>The method invoked when a new day starts.</summary>
    public void OnDayStarted()
    {
        this.Monitor.VerboseLog("Updating context: new day started.");

        this.TokenManager.IsSaveParsed = true;
        this.TokenManager.IsSaveBasicInfoLoaded = true;

        this.UpdateContext(ContextUpdateType.All);
    }

    /// <summary>The method invoked when the in-game clock changes.</summary>
    public void OnTimeChanged()
    {
        this.Monitor.VerboseLog("Updating context: clock changed.");
        this.UpdateContext(ContextUpdateType.OnTimeChange);
    }

    /// <summary>The method invoked when the player warps.</summary>
    public void OnWarped()
    {
        this.Monitor.VerboseLog("Updating context: player warped.");
        this.UpdateContext(ContextUpdateType.OnLocationChange);
    }

    /// <summary>Raised after the game performs its overall update tick (≈60 times per second).</summary>
    public void OnUpdateTicked()
    {
        this.IsFirstTick = false;

        if (this.QueuedForConfigUpdates.Any())
        {
            foreach (var contentPack in this.QueuedForConfigUpdates)
                this.ApplyNewConfig(contentPack);

            this.QueuedForConfigUpdates.Clear();
        }
    }

    /// <summary>Raised after the game language is changed, and after SMAPI handles the change.</summary>
    public void OnLocaleChanged()
    {
        // update if locale changes after initialization
        if (!this.IsFirstTick)
            this.UpdateContext(ContextUpdateType.All);
    }

    /// <summary>Raised after a content pack's configuration changed.</summary>
    /// <param name="contentPack">The content pack instance.</param>
    public void OnContentPackConfigChanged(LoadedContentPack contentPack)
    {
        this.QueuedForConfigUpdates.Add(contentPack);
    }

    /// <summary>Update the current context.</summary>
    /// <param name="updateType">The context update type.</param>
    public void UpdateContext(ContextUpdateType updateType)
    {
        this.TokenManager.UpdateContext(out IInvariantSet changedGlobalTokens);
        this.PatchManager.UpdateContext(this.Helper.GameContent, changedGlobalTokens, updateType);
    }

    /// <summary>Reload a content pack's tokens and patches for this screen.</summary>
    /// <param name="contentPack">The content pack to reload. Its content and config should already be reloaded, and its patches unloaded.</param>
    /// <remarks>This has no effect on <see cref="ContentConfig.CustomLocations"/>.</remarks>
    public void ReloadContentPack(LoadedContentPack contentPack)
    {
        this.TokenManager.ClearLocalToken(contentPack.ContentPack);

        this.LoadContentPacks([contentPack], this.InstalledMods, loadCustomLocations: false);

        if (contentPack.Content.CustomLocations.Any() || this.CustomLocationManager.GetCustomLocationData().Any(location => location.ContentPack.Manifest.UniqueID == contentPack.Manifest.UniqueID))
            this.Monitor.Log($"Content pack '{contentPack.Manifest.Name}' uses the deprecated {nameof(ContentConfig.CustomLocations)} field, which can't be reloaded. You'll need to restart the game to apply changes to it.", LogLevel.Info);
    }

    /*********
    ** Private methods
    *********/
    /// <summary>Load the patches from all registered content packs.</summary>
    /// <param name="contentPacks">The content packs to load.</param>
    /// <param name="installedMods">The mod IDs which are currently installed.</param>
    /// <param name="loadCustomLocations">Whether to load the content packs' custom locations. This should only be enabled for the initial load, since custom locations can't be reloaded.</param>
    /// <returns>Returns the loaded content pack IDs.</returns>
    [SuppressMessage("ReSharper", "AccessToModifiedClosure", Justification = "The value is used immediately, so this isn't an issue.")]
    private void LoadContentPacks(IEnumerable<LoadedContentPack> contentPacks, IInvariantSet installedMods, bool loadCustomLocations)
    {
        // load content packs
        foreach (LoadedContentPack current in contentPacks)
        {
            this.Monitor.VerboseLog($"Loading content pack '{current.Manifest.Name}'...");

            try
            {
                ContentConfig content = current.Content;
                InvariantDictionary<ConfigField> config = current.Config;

                // load tokens
                ModTokenContext modContext = this.TokenManager.TrackLocalTokens(current.ContentPack);
                TokenParser tokenParser = new TokenParser(modContext, current.Manifest, current.Migrator, installedMods);
                {
                    // load config.json
                    if (config.Any())
                        this.Monitor.VerboseLog($"   found config.json with {config.Count} fields...");

                    // load config tokens
                    foreach (KeyValuePair<string, ConfigField> pair in config)
                        this.AddConfigToken(pair.Key, pair.Value, modContext, current);

                    IDictionary<string, int> dynamicTokenCountByName = new InvariantDictionary<int>();
                    foreach (DynamicTokenConfig entry in content.DynamicTokens)
                    {
                        this.AddDynamicToken(current, config, modContext, tokenParser, dynamicTokenCountByName, entry);
                    }
                }

                // load alias token names
                {
                    InvariantDictionary<string?> aliasTokenNames = new();
                    foreach ((string key, string? value) in content.AliasTokenNames)
                        aliasTokenNames[key.Trim()] = value?.Trim();

                    foreach ((string key, string? value) in aliasTokenNames)
                    {
                        void LogSkip(string reason) => this.Monitor.Log($"Ignored {current.Manifest.Name} > alias token name '{key}': {reason}", LogLevel.Warn);

                        if (string.IsNullOrWhiteSpace(key))
                            LogSkip("the alias can't be blank.");
                        else if (string.IsNullOrWhiteSpace(value))
                            LogSkip("the target value can't be blank.");
                        else if (aliasTokenNames.ContainsKey(value))
                            LogSkip("you can't create an alias which targets another alias.");
                        else if (Enum.TryParse<ConditionType>(key, true, out _))
                            LogSkip("you can't create an alias with the same name as a global token.");
                        else if (config.ContainsKey(key))
                            LogSkip("you can't create an alias with the same name as a config token.");
                        else
                            modContext.AddAliasTokenName(key, value);
                    }
                }

                // load patches
                this.PatchLoader.LoadPatches(
                    contentPack: current,
                    rawPatches: content.Changes,
                    inheritLocalTokens: null,
                    rootIndexPath: [current.Index],
                    path: current.LogPath,
                    parentPatch: null
                );

                // load custom locations
                if (loadCustomLocations)
                {
                    foreach (CustomLocationConfig? location in content.CustomLocations)
                    {
                        if (!this.CustomLocationManager.TryAddCustomLocationConfig(location, current.ContentPack, out string? error))
                            this.Monitor.Log($"Ignored {current.Manifest.Name} > custom location '{location?.Name}': {error}", LogLevel.Warn);
                    }
                }
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"Error loading content pack '{current.Manifest.Name}'. Technical details:\n{ex}", LogLevel.Error);
            }
        }

        if (loadCustomLocations)
            this.CustomLocationManager.EnforceUniqueNames();
    }

    /// <summary>Register a dynamic token for a content pack, possibly one with includes.</summary>
    /// <param name="current">Content pack</param>
    /// <param name="config">Registered config tokens</param>
    /// <param name="modContext">Token context</param>
    /// <param name="tokenParser">Token parser</param>
    /// <param name="dynamicTokenCountByName">Counter for number of times a specific dynamic token has been referenced</param>
    /// <param name="entry">Dynamic token info</param>
    /// <param name="parent">Parent dynamic token contextual entity</param>
    /// <param name="requiredModIDs">Parent required mod IDs</param>
    /// <returns></returns>
    private bool AddDynamicToken(LoadedContentPack current, InvariantDictionary<ConfigField> config, ModTokenContext modContext, TokenParser tokenParser, IDictionary<string, int> dynamicTokenCountByName, DynamicTokenConfig entry, DynamicTokenContextual? parent = null, MutableInvariantSet? requiredModIDs = null)
    {
        void LogSkip(string reason) => this.Monitor.Log($"Ignored {current.Manifest.Name} > dynamic token '{entry.Name}': {reason}", LogLevel.Warn);

        // validate token
        if (!string.IsNullOrWhiteSpace(entry.IncludeFromFile))
        {
            if (!current.ContentPack.HasFile(entry.IncludeFromFile))
            {
                LogSkip($"the token include from file '{entry.IncludeFromFile}' does not exist.");
                return false;
            }
            if (dynamicTokenCountByName.ContainsKey(entry.IncludeFromFile))
            {
                LogSkip($"the token include from file '{entry.IncludeFromFile}' has already been included once.");
                return false;
            }
            if (entry.IncludeFromFile.StartsWith(DynamicTokenContextual.DynamicTokenIncludePrefix))
            {
                LogSkip($"the token include from file cannot start with '{DynamicTokenContextual.DynamicTokenIncludePrefix}'.");
                return false;
            }
            var includeContent = current.ContentPack.ModContent.Load<ContentConfig>(entry.IncludeFromFile);
            if (!includeContent.DynamicTokens.Any())
            {
                LogSkip($"the file '{entry.IncludeFromFile}' doesn't have anything in the {nameof(includeContent.Changes)} field. Is the file formatted correctly?.");
                return false;
            }
            {
                var invalidFields = includeContent.GetInvalidFieldsForSubFile(nameof(ContentConfig.DynamicTokens));
                if (invalidFields.Any())
                {
                    LogSkip($"the file '{entry.IncludeFromFile}' contains fields which aren't allowed for a dynamic token include file ({string.Join(", ", invalidFields.OrderByHuman())}).");
                    return false;
                }
            }

            // Case 1: Dynamic token include group

            LogPathBuilder localPath = MakeDynamicTokenLocalPath(current, dynamicTokenCountByName, entry, entry.IncludeFromFile);
            // parse conditions
            Condition[] conditions;
            {
                if (!this.PatchLoader.TryParseConditions(entry.When, tokenParser, localPath.With(nameof(entry.When)), out conditions, ref requiredModIDs, out string? conditionError))
                {
                    LogSkip($"its {nameof(DynamicTokenConfig.When)} field is invalid: {conditionError}.");
                    return false;
                }
            }
            // add token group if it has conditions
            DynamicTokenContextual? tokenInclude = null;
            if (parent != null || conditions.Any())
            {
                tokenInclude = modContext.AddDynamicTokenInclude(entry.IncludeFromFile, conditions, parent);
            }
            // add tokens
            foreach (DynamicTokenConfig subEntry in includeContent.DynamicTokens)
            {
                this.AddDynamicToken(current, config, modContext, tokenParser, dynamicTokenCountByName, subEntry, tokenInclude, requiredModIDs);
            }
            return true;

        }
        else if (!string.IsNullOrWhiteSpace(entry.Name))
        {
            if (entry.Name.Contains(InternalConstants.PositionalInputArgSeparator))
            {
                LogSkip($"the token name can't have positional input arguments ({InternalConstants.PositionalInputArgSeparator} character).");
                return false;
            }
            if (Enum.TryParse<ConditionType>(entry.Name, true, out _))
            {
                LogSkip("the token name is already used by a global token.");
                return false;
            }
            if (config.ContainsKey(entry.Name))
            {
                LogSkip("the token name is already used by a config token.");
                return false;
            }
            if (entry.Name.StartsWith(DynamicTokenContextual.DynamicTokenIncludePrefix))
            {
                LogSkip($"the token name cannot start with '{DynamicTokenContextual.DynamicTokenIncludePrefix}'.");
                return false;
            }

            // CASE 2: Concrete dynamic token

            LogPathBuilder localPath = MakeDynamicTokenLocalPath(current, dynamicTokenCountByName, entry, entry.Name);
            // parse conditions
            MutableInvariantSet? thisRequiredModIDs = requiredModIDs != null ? new(requiredModIDs) : null;
            Condition[] conditions;
            {
                if (!this.PatchLoader.TryParseConditions(entry.When, tokenParser, localPath.With(nameof(entry.When)), out conditions, ref thisRequiredModIDs, out string? conditionError))
                {
                    LogSkip($"its {nameof(DynamicTokenConfig.When)} field is invalid: {conditionError}.");
                    return false;
                }
            }
            IInvariantSet assumeModIds = thisRequiredModIDs?.Lock() ?? InvariantSets.Empty;

            // parse values
            IManagedTokenString? values;
            if (!string.IsNullOrWhiteSpace(entry.Value))
            {
                if (!tokenParser.TryParseString(entry.Value, assumeModIds, localPath.With(nameof(entry.Value)), out string? valueError, out values))
                {
                    LogSkip($"the token value is invalid: {valueError}");
                    return false;
                }
            }
            else
                values = new LiteralString("", localPath.With(nameof(entry.Value)));

            // add token
            modContext.AddDynamicToken(entry.Name, values, conditions, parent);
            return true;
        }
        else
        {
            LogSkip("the token entry must have either 'Name' or 'IncludeFromFile'.");
            return false;
        }
    }

    /// <summary>Create dynamic token specific log path builder.</summary>
    /// <param name="current">Current content pack</param>
    /// <param name="dynamicTokenCountByName">Counter for number of times a specific dynamic token has been referenced</param>
    /// <param name="entry">Dynamic token config entry</param>
    /// <param name="logPathLabel">Label to use in log</param>
    /// <returns></returns>
    private static LogPathBuilder MakeDynamicTokenLocalPath(LoadedContentPack current, IDictionary<string, int> dynamicTokenCountByName, DynamicTokenConfig entry, string logPathLabel)
    {
        LogPathBuilder localPath = current.LogPath.With(nameof(current.Content.DynamicTokens));
        dynamicTokenCountByName.TryAdd(logPathLabel, -1);
        int discriminator = ++dynamicTokenCountByName[logPathLabel];
        localPath = localPath.With($"{logPathLabel} {discriminator}");
        return localPath;
    }

    /// <summary>Reapply a content pack when its configuration changes.</summary>
    /// <param name="contentPack">The content pack to reapply.</param>
    private void ApplyNewConfig(LoadedContentPack contentPack)
    {
        // reset config tokens
        ModTokenContext modContext = this.TokenManager.TrackLocalTokens(contentPack.ContentPack);
        foreach (var token in contentPack.Config)
            this.AddConfigToken(token.Key, token.Value, modContext, contentPack);

        // update tokens
        this.TokenManager.UpdateContext(out _);

        // unload patches
        this.PatchLoader.UnloadPatchesLoadedBy(contentPack);

        // reload changes to force-reset config token references
        if (!contentPack.TryReloadContent(out string? loadContentError))
        {
            this.Monitor.Log($"Failed to reload content pack '{contentPack.Manifest.Name}' for configuration changes: {loadContentError}. The content pack may not be in a valid state.", LogLevel.Error); // should never happen
            return;
        }

        // update patches
        this.PatchLoader.LoadPatches(
            contentPack: contentPack,
            rawPatches: contentPack.Content.Changes,
            inheritLocalTokens: null,
            rootIndexPath: [contentPack.Index],
            path: contentPack.LogPath,
            parentPatch: null
        );

        // apply any changes
        this.UpdateContext(ContextUpdateType.All);
    }

    /// <summary>Register a config token for a content pack.</summary>
    /// <param name="name">The field name.</param>
    /// <param name="field">The config field.</param>
    /// <param name="modContext">The mod context to which to add the token.</param>
    /// <param name="contentPack">The content pack for which to add the token.</param>
    private void AddConfigToken(string name, ConfigField field, ModTokenContext modContext, LoadedContentPack contentPack)
    {
        modContext.RemoveLocalToken(name); // only needed when resetting a token for Generic Mod Config Menu, but has no effect otherwise

        IValueProvider valueProvider = new ImmutableValueProvider(
            name: name,
            values: field.Value,
            allowedValues: field.AllowValues,
            canHaveMultipleValues: field.AllowMultiple,
            isMutable: true // avoid inlining config values since they can be edited at runtime (e.g. via Generic Mod Config Menu)
        );
        IToken token = new Token(valueProvider, scope: contentPack.Manifest.UniqueID);
        modContext.AddLocalToken(token);
    }
}
