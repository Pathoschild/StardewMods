using System.Linq;
using ContentPatcher.Framework.TextOperations;
using Newtonsoft.Json;

namespace ContentPatcher.Framework.ConfigModels;

/// <summary>The input settings for a <see cref="PatchConfig.TextOperations"/> field.</summary>
internal class TextOperationConfig
{
    /*********
    ** Accessors
    *********/
    /****
    ** Common fields
    ****/
    /// <summary>The text operation to perform.</summary>
    public string? Operation { get; }

    /// <summary>The specific text field to change as a breadcrumb path. Each value in the list represents a field to navigate into.</summary>
    public string?[] Target { get; }

    /// <summary>The text between values in a delimited string.</summary>
    public string? Delimiter { get; }

    /// <summary>When applying <see cref="Delimiter"/>, how many delimited values to skip at the start of the text.</summary>
    /// <remarks>This only changes which text can be replaced by the text operation. It doesn't remove the skipped portion from the final result.</remarks>
    public int DelimiterStart { get; } = 0;

    /// <summary>When applying <see cref="Delimiter"/>, separate the text into groups of this many values, keeping inner delimiters.</summary>
    public int DelimiterStep { get; } = 1;

    /****
    ** Append/Prepend/ReplaceDelimited
    ****/
    /// <summary>The operation value (e.g. the value to append or replace with).</summary>
    public string? Value { get; }

    /****
    ** RemoveDelimited/ReplaceDelimited
    ****/
    /// <summary>The value to match in the text.</summary>
    public string? Search { get; }

    /// <summary>Which delimited values should be matched.</summary>
    public string? ReplaceMode { get; }


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="operation"><inheritdoc cref="Operation" path="/summary"/></param>
    /// <param name="target"><inheritdoc cref="Target" path="/summary"/></param>
    /// <param name="value"><inheritdoc cref="Value" path="/summary"/></param>
    /// <param name="delimiter"><inheritdoc cref="Delimiter" path="/summary"/></param>
    /// <param name="delimiterStart"><inheritdoc cref="DelimiterStart" path="/summary"/></param>
    /// <param name="delimiterStep"><inheritdoc cref="DelimiterStep" path="/summary"/></param>
    /// <param name="search"><inheritdoc cref="Search" path="/summary"/></param>
    /// <param name="replaceMode"><inheritdoc cref="ReplaceMode" path="/summary"/></param>
    [JsonConstructor]
    public TextOperationConfig(string? operation, string?[]? target, string? value, string? delimiter, int delimiterStart, int delimiterStep, string? search, string? replaceMode)
    {
        this.Operation = operation;
        this.Target = target ?? [];
        this.Value = value;
        this.Delimiter = delimiter;
        this.DelimiterStart = delimiterStart;
        this.DelimiterStep = delimiterStep;
        this.Search = search;
        this.ReplaceMode = replaceMode;
    }

    /// <summary>Construct an instance.</summary>
    /// <param name="other">The other instance to copy.</param>
    public TextOperationConfig(TextOperationConfig other)
        : this(
            operation: other.Operation,
            target: other.Target.ToArray(),
            value: other.Value,
            delimiter: other.Delimiter,
            delimiterStart: other.DelimiterStart,
            delimiterStep: other.DelimiterStep,
            search: other.Search,
            replaceMode: other.ReplaceMode
        )
    { }

    /// <summary>Get the delimiter options to apply, if any.</summary>
    public DelimitedTextHelper? GetDelimitedHelper()
    {
        if (string.IsNullOrEmpty(this.Delimiter))
            return null;
        return new(this.Delimiter, this.DelimiterStart, this.DelimiterStep);
    }
}
