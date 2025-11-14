using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using XBuff.XBuff.Types;

namespace XBuff.Core
{
    public class XBuffReader
    {
        private readonly XBuffTokens _tokens = new();

        public List<Dictionary<string, XBuffValue>> ReadTextMode(string data)
        {
            var lines = data.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) return new List<Dictionary<string, XBuffValue>>();

            // Parse header
            var headerLine = lines[0];
            if (!headerLine.StartsWith("#K[") || !headerLine.EndsWith("];"))
                throw new FormatException("Invalid XBuff header format");

            var keySection = headerLine[3..^2];
            var keys = keySection.Split(',');

            // Import key mappings
            for (byte i = 0; i < keys.Length; i++)
            {
                _tokens.GetOrCreateToken(keys[i]);
            }

            var results = new List<Dictionary<string, XBuffValue>>();

            // Parse data lines
            for (int i = 1; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (string.IsNullOrEmpty(line)) continue;

                if (!line.StartsWith('[') || !line.EndsWith(']'))
                    throw new FormatException($"Invalid record format at line {i + 1}");

                var valueSection = line[1..^1];
                var values = ParseValueArray(valueSection);

                if (values.Length != keys.Length)
                    throw new FormatException($"Value count mismatch at line {i + 1}");

                var record = new Dictionary<string, XBuffValue>();
                for (int j = 0; j < keys.Length; j++)
                {
                    record[keys[j]] = values[j];
                }

                results.Add(record);
            }

            return results;
        }

        private XBuffValue[] ParseValueArray(string valueSection)
        {
            var values = new List<XBuffValue>();
            var current = new StringBuilder();
            var inString = false;
            var escape = false;

            foreach (char c in valueSection)
            {
                if (escape)
                {
                    current.Append(c switch
                    {
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        _ => c
                    });
                    escape = false;
                }
                else if (c == '\\')
                {
                    escape = true;
                }
                else if (c == '"')
                {
                    inString = !inString;
                    if (!inString)
                    {
                        values.Add(new XBuffValue(current.ToString()));
                        current.Clear();
                    }
                }
                else if (c == ',' && !inString)
                {
                    if (current.Length > 0)
                    {
                        values.Add(ParseSimpleValue(current.ToString()));
                        current.Clear();
                    }
                }
                else
                {
                    current.Append(c);
                }
            }

            if (current.Length > 0)
            {
                values.Add(ParseSimpleValue(current.ToString()));
            }

            return values.ToArray();
        }

        private XBuffValue ParseSimpleValue(string value)
        {
            if (value == "null") return new XBuffValue(null);
            if (value == "true") return new XBuffValue(true);
            if (value == "false") return new XBuffValue(false);

            if (int.TryParse(value, out var intVal)) return new XBuffValue(intVal);
            if (double.TryParse(value, out var doubleVal)) return new XBuffValue(doubleVal);
            if (float.TryParse(value, out var floatVal)) return new XBuffValue(floatVal);

            return new XBuffValue(value);
        }

        public List<Dictionary<string, XBuffValue>> ReadBinaryMode(byte[] data)
        {
            using var stream = new MemoryStream(data);
            return ReadBinaryMode(stream);
        }

        public List<Dictionary<string, XBuffValue>> ReadBinaryMode(Stream stream)
        {
            using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);

            // Read token mappings
            var mappingCount = reader.ReadInt32();
            var mappings = new Dictionary<string, byte>();

            for (int i = 0; i < mappingCount; i++)
            {
                var token = reader.ReadByte();
                var key = reader.ReadString();
                mappings[key] = token;
            }

            _tokens.ImportMappings(mappings);

            var results = new List<Dictionary<string, XBuffValue>>();

            // Read records
            while (stream.Position < stream.Length)
            {
                var fieldCount = reader.ReadInt32();
                var record = new Dictionary<string, XBuffValue>();

                for (int i = 0; i < fieldCount; i++)
                {
                    var token = reader.ReadByte();
                    var value = ReadValue(reader);

                    if (_tokens.TryGetKey(token, out var key))
                    {
                        record[key!] = value;
                    }
                }

                results.Add(record);
            }

            return results;
        }

        private XBuffValue ReadValue(BinaryReader reader)
        {
            var type = (XBuffValueType)reader.ReadByte();

            return type switch
            {
                XBuffValueType.String => new XBuffValue(reader.ReadString()),
                XBuffValueType.Int32 => new XBuffValue(reader.ReadInt32()),
                XBuffValueType.Float => new XBuffValue(reader.ReadSingle()),
                XBuffValueType.Double => new XBuffValue(reader.ReadDouble()),
                XBuffValueType.Bool => new XBuffValue(reader.ReadBoolean()),
                XBuffValueType.Date => new XBuffValue(new DateOnly(
                    reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32())),
                XBuffValueType.DateTime => new XBuffValue(DateTime.FromBinary(reader.ReadInt64())),
                XBuffValueType.Binary => new XBuffValue(reader.ReadBytes(reader.ReadInt32())),
                XBuffValueType.Null => new XBuffValue(null),
                _ => throw new FormatException($"Unknown value type: {type}")
            };
        }
    }
}
