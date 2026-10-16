namespace XBuff.Constants;

public static class XBuffTag
{
    // FixInt (0x00 - 0x7F): 0 to 127
    public const byte FixIntMax = 0x7F;

    // FixStr (0x80 - 0x8F): Length 0 to 15
    public const byte FixStrBase = 0x80;
    public const byte FixStrMask = 0x0F;
    public const byte FixStrMax = 0x8F;

    // FixArray (0x90 - 0x9F): Count 0 to 15
    public const byte FixArrayBase = 0x90;
    public const byte FixArrayMask = 0x0F;
    public const byte FixArrayMax = 0x9F;

    // FixMap (0xA0 - 0xAF): Count 0 to 15
    public const byte FixMapBase = 0xA0;
    public const byte FixMapMask = 0x0F;
    public const byte FixMapMax = 0xAF;

    // Primitives
    public const byte Null = 0xC0;
    public const byte False = 0xC2;
    public const byte True = 0xC3;

    // Binary Blobs
    public const byte Bin8 = 0xC4;
    public const byte Bin16 = 0xC5;
    public const byte Bin32 = 0xC6;

    // Floats
    public const byte Float32 = 0xCA;
    public const byte Float64 = 0xCB;

    // Unsigned Integers
    public const byte UInt8 = 0xCC;
    public const byte UInt16 = 0xCD;
    public const byte UInt32 = 0xCE;
    public const byte UInt64 = 0xCF;

    // Signed Integers
    public const byte Int8 = 0xD0;
    public const byte Int16 = 0xD1;
    public const byte Int32 = 0xD2;
    public const byte Int64 = 0xD3;

    // Optimized Tabular Container
    public const byte TabularArray = 0xD4;

    // Extended Types
    public const byte Timestamp = 0xD6;
    public const byte Uuid = 0xD7;

    // Strings
    public const byte Str8 = 0xD9;
    public const byte Str16 = 0xDA;
    public const byte Str32 = 0xDB;

    // Arrays
    public const byte Array16 = 0xDC;
    public const byte Array32 = 0xDD;

    // Maps
    public const byte Map16 = 0xDE;
    public const byte Map32 = 0xDF;

    // Negative FixInt (0xE0 - 0xFF): -32 to -1
    public const byte NegativeFixIntMin = 0xE0;
}
