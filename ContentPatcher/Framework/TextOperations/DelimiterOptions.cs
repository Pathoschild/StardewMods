using ContentPatcher.Framework.ConfigModels;

namespace ContentPatcher.Framework.TextOperations;

/// <summary>How to split and join delimited values in the target text.</summary>
/// <param name="Delimiter"><inheritdoc cref="TextOperationConfig.Delimiter" path="/summary"/></param>
/// <param name="DelimiterSkip"><inheritdoc cref="TextOperationConfig.DelimiterSkip" path="/summary"/></param>
/// <param name="DelimiterStep"><inheritdoc cref="TextOperationConfig.DelimiterStep" path="/summary"/></param>
internal sealed record DelimiterOptions(string Delimiter, int DelimiterSkip, int DelimiterStep);
