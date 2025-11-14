using System.Text;

namespace XBuff.Types
{
    public enum XBuffValueType : byte
    {
        String = 0x01,
        Int32 = 0x02,
        Float = 0x03,
        Double = 0x04,
        Bool = 0x05,
        Date = 0x06,
        DateTime = 0x07,
        Null = 0x08,
        Binary = 0x09,
        Array = 0x0A
    }

    public readonly record struct XBuffValue
    {
        public object? Value { get; }
        public XBuffValueType Type { get; }

        public XBuffValue(object? value)
        {
            Value = value;
            Type = value switch
            {
                string => XBuffValueType.String,
                int => XBuffValueType.Int32,
                float => XBuffValueType.Float,
                double => XBuffValueType.Double,
                bool => XBuffValueType.Bool,
                DateOnly => XBuffValueType.Date,
                DateTime => XBuffValueType.DateTime,
                byte[] => XBuffValueType.Binary,
                XBuffValue[] => XBuffValueType.Array,
                null => XBuffValueType.Null,
                _ => throw new ArgumentException($"Unsupported type: {value?.GetType()}")
            };
        }

        public static implicit operator XBuffValue(string value) => new(value);
        public static implicit operator XBuffValue(int value) => new(value);
        public static implicit operator XBuffValue(double value) => new(value);
        public static implicit operator XBuffValue(bool value) => new(value);
        public static implicit operator XBuffValue(DateTime value) => new(value);
        public static implicit operator XBuffValue(DateOnly value) => new(value);
        public static implicit operator XBuffValue(XBuffValue[] values) => new(values);

        public XBuffValue[] AsArray() => (XBuffValue[])Value!;
        public string AsString() => (string)Value!;
        public int AsInt() => (int)Value!;
        public bool AsBool() => (bool)Value!;
        public double AsDouble() => (double)Value!;
        public DateOnly AsDate() => (DateOnly)Value!;
        public DateTime AsDateTime() => (DateTime)Value!;

        public bool IsArray => Type == XBuffValueType.Array;
        public bool IsNull => Type == XBuffValueType.Null;
    }

    public static class XBuffValueExtensions
    {
        public static string ToXBuffString(this XBuffValue value)
        {
            return value.Type switch
            {
                XBuffValueType.String => $"\"{EscapeString(value.AsString())}\"",
                XBuffValueType.Date => $"\"{value.AsDate().ToString("yyyy-MM-dd")}\"",
                XBuffValueType.DateTime => $"\"{value.AsDateTime().ToString("yyyy-MM-ddTHH:mm:ssZ")}\"",
                XBuffValueType.Array => FormatArray(value.AsArray()),
                XBuffValueType.Null => "null",
                XBuffValueType.Bool => value.AsBool().ToString().ToLowerInvariant(),
                _ => value.Value?.ToString() ?? "null"
            };
        }

        private static string FormatArray(XBuffValue[] array)
        {
            var items = array.Select(v => v.ToXBuffString());
            return $"[{string.Join(",", items)}]";
        }

        private static string EscapeString(string value)
        {
            var sb = new StringBuilder();
            foreach (char c in value)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '\"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }
    }
}
