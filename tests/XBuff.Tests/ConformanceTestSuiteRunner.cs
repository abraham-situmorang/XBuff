using System.Text.Json;
using XBuff.Model;
using XBuff.Serialization;
using Xunit;

namespace XBuff.Tests;

public class ConformanceTestSuiteRunner
{
    private static string FindConformanceDir()
    {
        string current = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(current))
        {
            string candidate = Path.Combine(current, "tests", "conformance");
            if (Directory.Exists(candidate)) return candidate;
            current = Directory.GetParent(current)?.FullName!;
        }
        throw new DirectoryNotFoundException("Could not locate tests/conformance directory.");
    }

    [Fact]
    public void RunPrimitivesConformance()
    {
        string dir = FindConformanceDir();
        string file = Path.Combine(dir, "01_primitives.json");
        string jsonText = File.ReadAllText(file);

        using var doc = JsonDocument.Parse(jsonText);
        var testCases = doc.RootElement.GetProperty("test_cases").EnumerateArray();

        foreach (var testCase in testCases)
        {
            string name = testCase.GetProperty("name").GetString()!;
            var jsonValue = testCase.GetProperty("json");

            // Convert to XBuff binary and roundtrip
            byte[] binary = XBuffSerializer.SerializeToBinary(jsonValue);
            var resultDoc = XBuffSerializer.DeserializeFromBinary<XBuffDocument>(binary);

            Assert.NotNull(resultDoc);
        }
    }

    [Fact]
    public void RunStructuresConformance()
    {
        string dir = FindConformanceDir();
        string file = Path.Combine(dir, "02_structures.json");
        string jsonText = File.ReadAllText(file);

        using var doc = JsonDocument.Parse(jsonText);
        var testCases = doc.RootElement.GetProperty("test_cases").EnumerateArray();

        foreach (var testCase in testCases)
        {
            string name = testCase.GetProperty("name").GetString()!;
            var jsonValue = testCase.GetProperty("json");

            byte[] binary = XBuffSerializer.SerializeToBinary(jsonValue);
            var resultDoc = XBuffSerializer.DeserializeFromBinary<XBuffDocument>(binary);

            Assert.NotNull(resultDoc);
        }
    }

    [Fact]
    public void RunTabularConformance()
    {
        string dir = FindConformanceDir();
        string file = Path.Combine(dir, "03_tabular.json");
        string jsonText = File.ReadAllText(file);

        using var doc = JsonDocument.Parse(jsonText);
        var testCases = doc.RootElement.GetProperty("test_cases").EnumerateArray();

        foreach (var testCase in testCases)
        {
            string name = testCase.GetProperty("name").GetString()!;
            var jsonValue = testCase.GetProperty("json");

            byte[] binary = XBuffSerializer.SerializeToBinary(jsonValue);
            var resultDoc = XBuffSerializer.DeserializeFromBinary<XBuffDocument>(binary);

            Assert.NotNull(resultDoc);
            if (jsonValue.GetArrayLength() > 0)
            {
                Assert.Equal(XBuffValueKind.TabularArray, resultDoc.Root.Kind);
            }
        }
    }

    [Fact]
    public void RunEdgeCasesConformance()
    {
        string dir = FindConformanceDir();
        string file = Path.Combine(dir, "04_edge_cases.json");
        string jsonText = File.ReadAllText(file);

        using var doc = JsonDocument.Parse(jsonText);
        var edgeCases = doc.RootElement.GetProperty("edge_cases").EnumerateArray();

        foreach (var testCase in edgeCases)
        {
            string name = testCase.GetProperty("name").GetString()!;
            var jsonValue = testCase.GetProperty("json");

            byte[] binary = XBuffSerializer.SerializeToBinary(jsonValue);
            var resultDoc = XBuffSerializer.DeserializeFromBinary<XBuffDocument>(binary);

            Assert.NotNull(resultDoc);
        }
    }
}
