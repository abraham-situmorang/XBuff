namespace XBuff.Constants;

public static class XBuffConstants
{
    public static ReadOnlySpan<byte> MagicBytes => "XBUF"u8;

    public const byte CurrentVersion = 0x02;

    public const int MaxRecursionDepth = 64;

    [Flags]
    public enum HeaderFlags : byte
    {
        None = 0x00,
        Compressed = 0x01,
        Streaming = 0x02
    }
}
