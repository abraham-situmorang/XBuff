using System.Text.Json;
using XBuff.Constants;
using XBuff.Model;
using XBuff.Serialization;
using Xunit;

namespace XBuff.Tests;

public class BinarySerializationTests
{
    [Fact]
    public void TestNullRoundTrip()
    {
        byte[] bytes = XBuffSerializer.SerializeToBinary<object?>(null);
        Assert.Equal(XBuffConstants.MagicBytes.ToArray(), bytes[..4]);
        Assert.Equal(XBuffConstants.CurrentVersion, bytes[4]);

        var result = XBuffSerializer.DeserializeFromBinary<object?>(bytes);
        Assert.Null(result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TestBooleanRoundTrip(bool value)
    {
        byte[] bytes = XBuffSerializer.SerializeToBinary(value);
        bool result = XBuffSerializer.DeserializeFromBinary<bool>(bytes);
        Assert.Equal(value, result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(127)]
    [InlineData(-1)]
    [InlineData(-32)]
    [InlineData(-100)]
    [InlineData(200)]
    [InlineData(100000)]
    [InlineData(9007199254740991L)]
    public void TestIntegerRoundTrip(long value)
    {
        byte[] bytes = XBuffSerializer.SerializeToBinary(value);
        long result = XBuffSerializer.DeserializeFromBinary<long>(bytes);
        Assert.Equal(value, result);
    }

    [Fact]
    public void TestFloatRoundTrip()
    {
        double pi = 3.141592653589793;
        byte[] bytes = XBuffSerializer.SerializeToBinary(pi);
        double result = XBuffSerializer.DeserializeFromBinary<double>(bytes);
        Assert.Equal(pi, result, precision: 12);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Hello XBuff")]
    [InlineData("Halo Dunia! 🚀 🇮🇩")]
    [InlineData("Multiline\nString\r\nWith\tTabs and \"Quotes\"")]
    public void TestStringRoundTrip(string value)
    {
        byte[] bytes = XBuffSerializer.SerializeToBinary(value);
        string? result = XBuffSerializer.DeserializeFromBinary<string>(bytes);
        Assert.Equal(value, result);
    }

    public record Customer(int Id, string Name, string Email, bool Active, double Balance);

    [Fact]
    public void TestPocoObjectRoundTrip()
    {
        var customer = new Customer(101, "Abraham Situmorang", "abraham@example.com", true, 1250000.50);

        byte[] bytes = XBuffSerializer.SerializeToBinary(customer);
        var result = XBuffSerializer.DeserializeFromBinary<Customer>(bytes);

        Assert.NotNull(result);
        Assert.Equal(customer.Id, result.Id);
        Assert.Equal(customer.Name, result.Name);
        Assert.Equal(customer.Email, result.Email);
        Assert.Equal(customer.Active, result.Active);
        Assert.Equal(customer.Balance, result.Balance);
    }

    [Fact]
    public void TestTabularCollectionCompressionEfficiency()
    {
        var customers = Enumerable.Range(1, 100).Select(i => new Customer(
            Id: i,
            Name: $"Customer Name Number {i}",
            Email: $"customer{i}@company-domain-long-example.com",
            Active: i % 2 == 0,
            Balance: i * 150.75
        )).ToList();

        // Standard JSON size
        string json = JsonSerializer.Serialize(customers);
        int jsonByteCount = System.Text.Encoding.UTF8.GetByteCount(json);

        // XBuff Binary size (Tabular optimized)
        byte[] xbuffBytes = XBuffSerializer.SerializeToBinary(customers);

        // XBuff Compressed size
        byte[] xbuffCompressed = XBuffSerializer.SerializeToBinary(customers, new XBuffSerializerOptions { Compress = true });

        // Verify deserialization
        var roundtripped = XBuffSerializer.DeserializeFromBinary<List<Customer>>(xbuffBytes);
        Assert.NotNull(roundtripped);
        Assert.Equal(100, roundtripped.Count);
        Assert.Equal(customers[0], roundtripped[0]);
        Assert.Equal(customers[99], roundtripped[99]);

        // Efficiency assertions:
        // XBuff uncompressed binary should be significantly smaller than standard JSON
        Assert.True(xbuffBytes.Length < jsonByteCount, 
            $"Expected XBuff ({xbuffBytes.Length}B) to be smaller than JSON ({jsonByteCount}B).");

        // XBuff compressed should be even more compact
        Assert.True(xbuffCompressed.Length < xbuffBytes.Length,
            $"Expected compressed XBuff ({xbuffCompressed.Length}B) to be smaller than uncompressed ({xbuffBytes.Length}B).");
    }

    [Fact]
    public void TestTextModeGeneration()
    {
        var customer = new Customer(101, "Abraham", "abraham@example.com", true, 99.5);
        string text = XBuffSerializer.SerializeToText(customer);

        Assert.Contains("#K[", text);
        Assert.Contains("Id", text);
        Assert.Contains("Name", text);
        Assert.Contains("Abraham", text);
    }
}
