using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using ContentPatcher.Framework.Constants;

namespace ContentPatcher.Framework.TextOperations;

/// <summary>A text operation which parses a field's current value as a delimited list of values, and performs an action for those matching a search value.</summary>
internal abstract class BaseDelimitedTextOperation : BaseTextOperation
{
    /*********
    ** Accessors
    *********/
    /// <summary>The value to match.</summary>
    public ITokenString Search { get; }

    /// <summary>How to split and join delimited values in the target text.</summary>
    public DelimiterOptions Delimiter { get; }

    /// <summary>Which delimited values the action should be applied to.</summary>
    public TextOperationReplaceMode ReplaceMode { get; }


    /*********
    ** Public methods
    *********/
    /// <inheritdoc />
    [return: NotNullIfNotNull(nameof(text))]
    public override string? Apply(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        // get search
        string? search = this.Search.Value;
        if (search is null)
            return text;

        // get values
        string delimiter = this.Delimiter.Delimiter;
        string[] rawValues = text.Split(delimiter);
        int skip = Math.Clamp(this.Delimiter.DelimiterStart, 0, rawValues.Length);
        int step = Math.Max(this.Delimiter.DelimiterStep, 1);
        IReadOnlyList<string> values = GroupValuesForOperation(rawValues, delimiter, skip, step);

        // apply
        var mutableValues = new Lazy<IList<string>>(() => new List<string>(values));
        {
            int prevCount = values.Count;
            switch (this.ReplaceMode)
            {
                case TextOperationReplaceMode.First:
                    for (int i = 0; i < prevCount; i++)
                    {
                        if (values[i] == search)
                        {
                            this.ApplyToValue(values, mutableValues, i);
                            break;
                        }
                    }
                    break;

                case TextOperationReplaceMode.Last:
                    for (int i = prevCount - 1; i >= 0; i--)
                    {
                        if (values[i] == search)
                        {
                            this.ApplyToValue(values, mutableValues, i);
                            break;
                        }
                    }
                    break;

                case TextOperationReplaceMode.All:
                    for (int i = prevCount - 1; i >= 0; i--)
                    {
                        if (values[i] == search)
                            this.ApplyToValue(values, mutableValues, i);
                    }
                    break;
            }
        }

        // update field
        if (!mutableValues.IsValueCreated)
            return text;

        return skip > 0
            ? string.Join(delimiter, rawValues.Take(skip).Concat(mutableValues.Value))
            : string.Join(delimiter, mutableValues.Value);
    }


    /*********
    ** Protected methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="operation">The text operation to perform.</param>
    /// <param name="target">The specific text field to change as a breadcrumb path. Each value in the list represents a field to navigate into.</param>
    /// <param name="search">The value to match.</param>
    /// <param name="delimiter">How to split and join delimited values in the target text.</param>
    /// <param name="replaceMode">Which delimited values the action should be applied to.</param>
    protected BaseDelimitedTextOperation(TextOperationType operation, ICollection<IManagedTokenString> target, IManagedTokenString search, DelimiterOptions delimiter, TextOperationReplaceMode replaceMode)
        : base(operation, target)
    {
        this.Search = search;
        this.Delimiter = delimiter;
        this.ReplaceMode = replaceMode;

        this.Contextuals.Add(search);
    }

    /// <summary>Apply the operation to a matched delimited value.</summary>
    /// <param name="values">The original values before this operation was applied.</param>
    /// <param name="mutableValues">The modified values. Accessing the value will mark it modified.</param>
    /// <param name="index">The index of the delimited value that was matched in <paramref name="values"/>. When applying a <see cref="TextOperationReplaceMode.All"/> operation, the list is iterated in reverse order, so you can safely remove values without offsetting the index.</param>
    protected abstract void ApplyToValue(IReadOnlyList<string> values, Lazy<IList<string>> mutableValues, int index);

    /// <summary>Get the values which can be matched and edited by the operation, omitting values for <paramref name="skip"/> and combining them for <paramref name="step"/>.</summary>
    /// <param name="rawValues">The values split by the delimiter.</param>
    /// <param name="delimiter">The text between values in a delimited string.</param>
    /// <param name="skip">The number of values at the start of <paramref name="rawValues"/> which should be ignored by the operation.</param>
    /// <param name="step">The target number of values in each group.</param>
    private static IReadOnlyList<string> GroupValuesForOperation(string[] rawValues, string delimiter, int skip, int step)
    {
        if (skip == 0 && step == 1)
            return rawValues;

        var groups = new List<string>((rawValues.Length - skip) / step + 1);
        for (int i = skip; i < rawValues.Length; i += step)
        {
            int count = Math.Min(step, rawValues.Length - i);
            string value = string.Join(delimiter, rawValues, i, count);
            groups.Add(value);
        }

        return groups;
    }
}
