using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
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

        // apply
        // 1. the string builder accumulates the final replaced string
        // 2. search for delim, advancing searchIdx each time
        // 3. when count number of delim has been found, check string from consumeIdx to now against search
        //      a. matched: do ApplyToValue if
        //      b. not matched: put original value on string builder
        //      c. regardless: advance consumeIdx
        // 4. after main while loop finishes, handle the remaining span if any
        //
        // For ReplaceMode=First: break after first successful apply
        // For ReplaceMode=Last: instead of immediate apply, store the match, then apply at the end when lastness is confirmed
        string result;
        {
            ReadOnlySpan<char> delimSpan = this.Delimiter.Delimiter.AsSpan();
            int delimWidth = delimSpan.Length;
            int start = Math.Max(this.Delimiter.DelimiterStart, 0);
            int step = Math.Max(this.Delimiter.DelimiterStep, 1);
            int count = 0;

            int consumeIdx = 0;
            int searchIdx = 0;
            int searchIdxStep;
            ReadOnlySpan<char> textSpan = text.AsSpan();
            StringBuilder stringBuilder = new();

            ReadOnlySpan<char> searchSpan = search.AsSpan();
            ReadOnlySpan<char> foundSpan;

            int replaceModeLastPos = -1;
            ReadOnlySpan<char> replaceModeLastFoundSpan = text.AsSpan();

            while ((searchIdxStep = textSpan[searchIdx..].IndexOf(delimSpan)) > 0)
            {
                searchIdx += searchIdxStep;
                count++;
                if (count >= start && (count - start) % step == 0)
                {
                    foundSpan = textSpan[consumeIdx..searchIdx];
                    if (foundSpan.SequenceEqual(searchSpan))
                    {
                        // TODO: this implementation for Last does more work than a real backwards search
                        // TODO: maybe look at refactoring ReplaceMode to ReplaceDirection
                        if (this.ReplaceMode == TextOperationReplaceMode.Last)
                        {
                            // if we previous matched an element, insert it where it should have gone
                            if (replaceModeLastPos != -1)
                            {
                                InsertWithDelim(stringBuilder, replaceModeLastPos, replaceModeLastFoundSpan, delimSpan);
                            }
                            replaceModeLastPos = stringBuilder.Length;
                            replaceModeLastFoundSpan = foundSpan;
                        }
                        else
                        {
                            this.ApplyToValue(stringBuilder, foundSpan, delimSpan);
                            if (this.ReplaceMode == TextOperationReplaceMode.First)
                            {
                                // immediately append the rest and break
                                AppendWithDelim(stringBuilder, textSpan[(searchIdx + delimWidth)..], delimSpan);
                                consumeIdx = textSpan.Length;
                                break;
                            }
                        }
                    }
                    else
                    {
                        AppendWithDelim(stringBuilder, foundSpan, delimSpan);
                    }
                    consumeIdx = searchIdx + delimWidth;
                }
                searchIdx += delimWidth;
            }
            // search is done, deal with remaining text
            if (consumeIdx < textSpan.Length)
            {
                foundSpan = textSpan[consumeIdx..];
                // we need to have seen 1 less than the required number of delim to consider this as a match
                if ((count - start) % step == (step - 1) && foundSpan.SequenceEqual(searchSpan))
                {
                    // this is not the real last match because the not deliminated final element is matched
                    if (replaceModeLastPos != -1)
                    {
                        InsertWithDelim(stringBuilder, replaceModeLastPos, replaceModeLastFoundSpan, delimSpan);
                    }
                    this.ApplyToValue(stringBuilder, foundSpan, delimSpan);
                }
                else
                {
                    // this is the real last match
                    if (replaceModeLastPos != -1)
                    {
                        this.ApplyToValue(stringBuilder, replaceModeLastFoundSpan, delimSpan);
                    }
                    AppendWithDelim(stringBuilder, textSpan[consumeIdx..], delimSpan);
                }
            }
            else
            {
                // this is the real last match
                if (replaceModeLastPos != -1)
                {
                    this.ApplyToValue(stringBuilder, replaceModeLastFoundSpan, delimSpan);
                }
            }

            result = stringBuilder.ToString();
            stringBuilder.Clear();
        }

        return result;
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
    /// <param name="stringBuilder">The string builder to append to.</param>
    /// <param name="valueSpan">The prior value matched by delimiter.</param>
    /// <param name="delimSpan">The delimitor.</param>
    protected abstract void ApplyToValue(StringBuilder stringBuilder, ReadOnlySpan<char> valueSpan, ReadOnlySpan<char> delimSpan);


    /// <summary>
    /// Append value to string builder, possibly with a delimiter.
    /// This is used to emulate string.Join behavior.
    /// </summary>
    /// <param name="stringBuilder">The string builder to append to.</param>
    /// <param name="valueSpan">Value to append.</param>
    /// <param name="delimSpan">Delimitor to append ahead of value when string builder not empty.</param>
    protected static void AppendWithDelim(StringBuilder stringBuilder, ReadOnlySpan<char> valueSpan, ReadOnlySpan<char> delimSpan)
    {
        if (stringBuilder.Length > 0)
            stringBuilder.Append(delimSpan);
        stringBuilder.Append(valueSpan);
    }

    /// <summary>
    /// Insert value to string builder at specific position, possibly with a delimiter.
    /// This is used to emulate string.Join behavior, it is only used for ReplaceMode=Last.
    /// </summary>
    /// <param name="stringBuilder">The string builder to insert to.</param>
    /// <param name="pos"></param>
    /// <param name="valueSpan"></param>
    /// <param name="delimSpan"></param>
    private static void InsertWithDelim(StringBuilder stringBuilder, int pos, ReadOnlySpan<char> valueSpan, ReadOnlySpan<char> delimSpan)
    {
        if (pos > 0)
            stringBuilder.Insert(pos, delimSpan);
        stringBuilder.Insert(pos + delimSpan.Length, valueSpan);
    }
}
