namespace ContentPatcher.Framework.TextOperations;

/// <summary>Helper record that handles splitting and joining of deliminated text for text operations</summary>
internal sealed record DelimitedTextHelper(string Delimiter, int DelimiterStart, int DelimiterStep);
