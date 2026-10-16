using System.Buffers;
using System.Text.Json;
using XBuff.Binary;
using XBuff.Model;
using XBuff.Text;

namespace XBuff.Serialization;

public static class XBuffSerializer
{
    public static byte[] SerializeToBinary<T>(T value, XBuffSerializerOptions? options = null)
    {
        options ??= XBuffSerializerOptions.Default;
        XBuffDocument document = ToDocument(value, options);
        return XBuffBinaryWriter.Write(document, compress: options.Compress);
    }

    public static void SerializeToBinary<T>(Stream stream, T value, XBuffSerializerOptions? options = null)
    {
        byte[] bytes = SerializeToBinary(value, options);
        stream.Write(bytes, 0, bytes.Length);
    }

    public static T? DeserializeFromBinary<T>(ReadOnlySpan<byte> bytes, XBuffSerializerOptions? options = null)
    {
        XBuffDocument doc = XBuffBinaryReader.Read(bytes);
        return FromDocument<T>(doc);
    }

    public static T? DeserializeFromBinary<T>(Stream stream, XBuffSerializerOptions? options = null)
    {
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return DeserializeFromBinary<T>(ms.ToArray(), options);
    }

    public static string SerializeToText<T>(T value, XBuffSerializerOptions? options = null)
    {
        options ??= XBuffSerializerOptions.Default;
        XBuffDocument document = ToDocument(value, options);
        return XBuffTextWriter.Write(document, indented: options.WriteIndented);
    }

    public static XBuffDocument ToDocument<T>(T value, XBuffSerializerOptions? options = null)
    {
        options ??= XBuffSerializerOptions.Default;

        if (value is XBuffDocument existingDoc)
        {
            return existingDoc;
        }

        if (value is XBuffElement element)
        {
            return XBuffDocument.Create(element);
        }

        // Convert POCO via System.Text.Json to JsonDocument
        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(value);
        using JsonDocument jsonDoc = JsonDocument.Parse(jsonBytes);

        XBuffElement root = ConvertJsonElement(jsonDoc.RootElement, options);
        return XBuffDocument.Create(root);
    }

    public static T? FromDocument<T>(XBuffDocument document)
    {
        if (typeof(T) == typeof(XBuffDocument))
        {
            return (T)(object)document;
        }
        if (typeof(T) == typeof(XBuffElement))
        {
            return (T)(object)document.Root;
        }

        // Convert XBuffElement to JSON bytes and deserialize to T
        using var memoryStream = new MemoryStream();
        using (var jsonWriter = new Utf8JsonWriter(memoryStream))
        {
            WriteElementToJsonWriter(jsonWriter, document.Root);
        }

        return JsonSerializer.Deserialize<T>(memoryStream.ToArray());
    }

    private static XBuffElement ConvertJsonElement(JsonElement json, XBuffSerializerOptions options)
    {
        switch (json.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return XBuffElement.Null;

            case JsonValueKind.True:
                return XBuffElement.True;

            case JsonValueKind.False:
                return XBuffElement.False;

            case JsonValueKind.Number:
                if (json.TryGetInt64(out long l)) return XBuffElement.FromInt64(l);
                return XBuffElement.FromDouble(json.GetDouble());

            case JsonValueKind.String:
                string str = json.GetString()!;
                if (DateTime.TryParse(str, out DateTime dt))
                {
                    return XBuffElement.FromTimestamp(dt.ToUniversalTime());
                }
                if (Guid.TryParse(str, out Guid guid))
                {
                    return XBuffElement.FromGuid(guid);
                }
                return XBuffElement.FromString(str);

            case JsonValueKind.Array:
                int count = json.GetArrayLength();

                // Check for Tabular optimization: array of uniform objects
                if (options.AutoDetectTabular && count > 0)
                {
                    bool isUniformObjectArray = true;
                    List<string>? uniformKeys = null;

                    foreach (var item in json.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object)
                        {
                            isUniformObjectArray = false;
                            break;
                        }

                        var keys = item.EnumerateObject().Select(p => p.Name).ToList();
                        if (uniformKeys == null)
                        {
                            uniformKeys = keys;
                        }
                        else if (!uniformKeys.SequenceEqual(keys))
                        {
                            isUniformObjectArray = false;
                            break;
                        }
                    }

                    if (isUniformObjectArray && uniformKeys != null && uniformKeys.Count > 0)
                    {
                        var rows = new List<IReadOnlyList<XBuffElement>>(count);
                        foreach (var item in json.EnumerateArray())
                        {
                            var row = new XBuffElement[uniformKeys.Count];
                            int c = 0;
                            foreach (var key in uniformKeys)
                            {
                                row[c++] = item.TryGetProperty(key, out var prop) 
                                    ? ConvertJsonElement(prop, options) 
                                    : XBuffElement.Null;
                            }
                            rows.Add(row);
                        }

                        return XBuffElement.FromTabular(uniformKeys, rows);
                    }
                }

                // Standard heterogeneous array
                var elements = new List<XBuffElement>(count);
                foreach (var item in json.EnumerateArray())
                {
                    elements.Add(ConvertJsonElement(item, options));
                }
                return XBuffElement.FromArray(elements);

            case JsonValueKind.Object:
                var dict = new Dictionary<string, XBuffElement>(StringComparer.Ordinal);
                foreach (var prop in json.EnumerateObject())
                {
                    dict[prop.Name] = ConvertJsonElement(prop.Value, options);
                }
                return XBuffElement.FromObject(dict);

            default:
                return XBuffElement.Null;
        }
    }

    private static void WriteElementToJsonWriter(Utf8JsonWriter writer, XBuffElement element)
    {
        switch (element.Kind)
        {
            case XBuffValueKind.Null:
                writer.WriteNullValue();
                break;

            case XBuffValueKind.Boolean:
                writer.WriteBooleanValue(element.GetBoolean());
                break;

            case XBuffValueKind.Integer:
                writer.WriteNumberValue(element.GetInt64());
                break;

            case XBuffValueKind.Float:
                writer.WriteNumberValue(element.GetDouble());
                break;

            case XBuffValueKind.String:
                writer.WriteStringValue(element.GetString());
                break;

            case XBuffValueKind.Bytes:
                writer.WriteBase64StringValue(element.GetBytes());
                break;

            case XBuffValueKind.Timestamp:
                writer.WriteStringValue(element.GetDateTimeUtc().ToString("O"));
                break;

            case XBuffValueKind.Uuid:
                writer.WriteStringValue(element.GetGuid());
                break;

            case XBuffValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteElementToJsonWriter(writer, item);
                }
                writer.WriteEndArray();
                break;

            case XBuffValueKind.Object:
                writer.WriteStartObject();
                foreach (var (key, val) in element.EnumerateObject())
                {
                    writer.WritePropertyName(key);
                    WriteElementToJsonWriter(writer, val);
                }
                writer.WriteEndObject();
                break;

            case XBuffValueKind.TabularArray:
                var tab = element.GetTabularData();
                writer.WriteStartArray();
                foreach (var row in tab.Rows)
                {
                    writer.WriteStartObject();
                    for (int c = 0; c < tab.Columns.Count; c++)
                    {
                        writer.WritePropertyName(tab.Columns[c]);
                        var cellVal = c < row.Count ? row[c] : XBuffElement.Null;
                        WriteElementToJsonWriter(writer, cellVal);
                    }
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                break;
        }
    }
}
