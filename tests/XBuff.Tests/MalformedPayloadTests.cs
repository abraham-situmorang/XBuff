using XBuff.Binary;
using XBuff.Exceptions;
using Xunit;

namespace XBuff.Tests;

public class MalformedPayloadTests
{
    [Fact]
    public void TestInvalidMagicThrows()
    {
        byte[] fakeMagic = "FAKE\x02\x00\x00"u8.ToArray();
        Assert.Throws<InvalidMagicException>(() => XBuffBinaryReader.Read(fakeMagic));
    }

    [Fact]
    public void TestUnsupportedVersionThrows()
    {
        byte[] badVersion = "XBUF\x09\x00\x00"u8.ToArray();
        var ex = Assert.Throws<UnsupportedVersionException>(() => XBuffBinaryReader.Read(badVersion));
        Assert.Equal(9, ex.Version);
    }

    [Fact]
    public void TestTruncatedHeaderThrows()
    {
        byte[] shortBuffer = "XBU"u8.ToArray();
        Assert.Throws<UnexpectedEndOfStreamException>(() => XBuffBinaryReader.Read(shortBuffer));
    }

    [Fact]
    public void TestKeyIndexOutOfBoundsThrows()
    {
        // Hex: "58425546" (XBUF), "02" (ver), "00" (flags), "01" (dict count: 1), "04" (len: 4), "6E616D65" ("name"),
        // "A1" (FixMap count 1), "05" (key ID: 5, but dict only has 1 key!), "84" (FixStr 4), "4A6F686E" ("John")
        byte[] raw = Convert.FromHexString("58425546020001046E616D65A105844A6F686E");
        Assert.Throws<KeyIndexOutOfBoundsException>(() => XBuffBinaryReader.Read(raw));
    }

    [Fact]
    public void TestTruncatedStringThrows()
    {
        // FixStr indicates 8 bytes, but stream ends with only 4 bytes
        byte[] raw = Convert.FromHexString("584255460200008848656C6C");
        Assert.Throws<UnexpectedEndOfStreamException>(() => XBuffBinaryReader.Read(raw));
    }
}
