using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using XBuff.XBuff.Types;

namespace XBuf.Core
{
    public class XBuffWriter
    {
        private readonly XBuffTokens _tokens = new();

        public string WriteTextMode(IEnumerable<Dictionary<string, XBuffValue>> records)
        {
            if (!records.Any()) return string.Empty;

            var firstRecord = records.First();
            var keys = firstRecord.Keys.ToArray();

            // Build key mapping
            var keyTokens = keys.Select(k => _tokens.GetOrCreateToken(k)).ToArray();

            var sb = new StringBuilder();

            // Write header: #K[key1,key2,...];
            sb.Append("#K[");
            sb.Append(string.Join(",", keys));
            sb.Append("];\n");

            // Write records
            foreach (var record in records)
            {
                sb.Append('[');
                var values = new List<string>();

                foreach (var key in keys)
                {
                    if (record.TryGetValue(key, out var value))
                    {
                        values.Append(FormatValue(value));
                    }
                    else
                    {
                        values.Append("null");
                    }
                }

                sb.Append(string.Join(",", values));
                sb.Append("]\n");
            }

            return sb.ToString().TrimEnd();
        }

        private static string FormatValue(XBuffValue value)
        {
            return value.Type switch
            {
                XBuffValueType.String => $"\"{EscapeString((string)value.Value!)}\"",
                XBuffValueType.Date => $"\"{((DateOnly)value.Value!).ToString("yyyy-MM-dd")}\"",
                XBuffValueType.DateTime => $"\"{((DateTime)value.Value!).ToString("yyyy-MM-ddTHH:mm:ssZ")}\"",
                XBuffValueType.Null => "null",
                _ => value.Value?.ToString()?.ToLowerInvariant() ?? "null"
            };
        }

        private static string EscapeString(string value)
        {
            return value.Replace("\\", "\\\\")
                       .Replace("\"", "\\\"")
                       .Replace("\n", "\\n")
                       .Replace("\r", "\\r")
                       .Replace("\t", "\\t");
        }

        public byte[] WriteBinaryMode(IEnumerable<Dictionary<string, XBuffValue>> records)
        {
            using var stream = new MemoryStream();
            WriteBinaryMode(stream, records);
            return stream.ToArray();
        }

        public void WriteBinaryMode(Stream stream, IEnumerable<Dictionary<string, XBuffValue>> records)
        {
            using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);

            // Write header: token mappings
            var mappings = _tokens.GetKeyMapping();
            writer.Write(mappings.Count);

            foreach (var (key, token) in mappings)
            {
                writer.Write(token);
                writer.Write(key);
            }

            // Write records
            foreach (var record in records)
            {
                writer.Write(record.Count);

                foreach (var (key, value) in record)
                {
                    var token = _tokens.GetOrCreateToken(key);
                    writer.Write(token);
                    WriteValue(writer, value);
                }
            }
        }

        private static void WriteValue(BinaryWriter writer, XBuffValue value)
        {
            writer.Write((byte)value.Type);

            switch (value.Type)
            {
                case XBuffValueType.String:
                    writer.Write((string)value.Value!);
                    break;
                case XBuffValueType.Int32:
                    writer.Write((int)value.Value!);
                    break;
                case XBuffValueType.Float:
                    writer.Write((float)value.Value!);
                    break;
                case XBuffValueType.Double:
                    writer.Write((double)value.Value!);
                    break;
                case XBuffValueType.Bool:
                    writer.Write((bool)value.Value!);
                    break;
                case XBuffValueType.Date:
                    var date = (DateOnly)value.Value!;
                    writer.Write(date.Year);
                    writer.Write(date.Month);
                    writer.Write(date.Day);
                    break;
                case XBuffValueType.DateTime:
                    var dt = (DateTime)value.Value!;
                    writer.Write(dt.ToBinary());
                    break;
                case XBuffValueType.Binary:
                    var bytes = (byte[])value.Value!;
                    writer.Write(bytes.Length);
                    writer.Write(bytes);
                    break;
                case XBuffValueType.Null:
                    // No data written for null
                    break;
            }
        }
    }
}
