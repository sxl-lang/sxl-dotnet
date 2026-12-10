namespace Sxl;

/// <summary>Unified Core 0.3 codec.</summary>
public static partial class SxlCodec
{
    public const string SxlSpecVersion = "0.3";
    public const int MaxDepth = 128;
    private static bool IsBare(string value) => IsIdentifier(value) && value is not ("true" or "false" or "null" or "NaN" or "Infinity");
    private static bool IsIdentifier(string value)
    {
        if (value.Length == 0 || !IsIdentStart(value[0])) return false;
        for (var i = 1; i < value.Length; i++) if (!IsIdentPart(value[i])) return false;
        return true;
    }
    private static bool IsIdentStart(char c) => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or '_';
    private static bool IsIdentPart(char c) => IsIdentStart(c) || c is >= '0' and <= '9';

}

public sealed class SxlParseException(string message, int offset) : FormatException($"{message} at offset {offset}")
{
    public int Offset { get; } = offset;
}
