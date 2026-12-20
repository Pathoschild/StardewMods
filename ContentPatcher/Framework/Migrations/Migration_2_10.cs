using System.Diagnostics.CodeAnalysis;
using ContentPatcher.Framework.ConfigModels;
using StardewModdingAPI;

namespace ContentPatcher.Framework.Migrations;

/// <summary>Migrates patches to format version 2.10.</summary>
[SuppressMessage("ReSharper", "InconsistentNaming", Justification = "Named for clarity.")]
internal class Migration_2_10 : BaseMigration
{
    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    public Migration_2_10()
        : base(new SemanticVersion(2, 10, 0)) { }

    /// <inheritdoc />
    public override bool TryMigrate(ref PatchConfig[] patches, [NotNullWhen(false)] out string? error)
    {
        if (!base.TryMigrate(ref patches, out error))
            return false;

        // 2.10 adds text operation `DelimiterStart` and `DelimiterStep` fields
        foreach (PatchConfig patch in patches)
        {
            foreach (TextOperationConfig? operation in patch.TextOperations)
            {
                if (operation is null)
                    continue;

                if (operation.DelimiterStart is not 0)
                {
                    error = this.GetNounPhraseError($"using the {nameof(operation.DelimiterStart)} text operation field");
                    return false;
                }
                if (operation.DelimiterStep is not (0 or 1))
                {
                    error = this.GetNounPhraseError($"using the {nameof(operation.DelimiterStep)} text operation field");
                    return false;
                }
            }
        }

        return true;
    }
}
