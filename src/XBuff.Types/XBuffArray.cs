using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace XBuff.Types
{
    public class XBuffArray
    {
        public static XBuffValue CreateArray(params object[] values)
        {
            return new XBuffValue(values.Select(v => new XBuffValue(v)).ToArray());
        }

        public static string FormatArray(XBuffValue[] array)
        {
            var items = array.Select(FormatArrayItem);
            return $"[{string.Join(",", items)}]";
        }

        private static string FormatArrayItem(XBuffValue value)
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

        public static bool IsArray(XBuffValue value)
            => value.Value is XBuffValue[];
    }

}
