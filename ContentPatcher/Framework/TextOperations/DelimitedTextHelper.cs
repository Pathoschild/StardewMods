using ContentPatcher.Framework.ConfigModels;

namespace ContentPatcher.Framework.TextOperations;

/// <summary>How to split and join delimited values in the target text.</summary>
/// <param name="Delimiter"><inheritdoc cref="TextOperationConfig.Delimiter" path="/summary"/></param>
/// <param name="DelimiterStart"><inheritdoc cref="TextOperationConfig.DelimiterStart" path="/summary"/></param>
/// <param name="DelimiterStep"><inheritdoc cref="TextOperationConfig.DelimiterStep" path="/summary"/></param>
internal sealed record DelimitedTextHelper(string Delimiter, int DelimiterStart, int DelimiterStep);
