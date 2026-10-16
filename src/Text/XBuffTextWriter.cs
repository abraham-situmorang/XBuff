using System.Text;
using XBuff.Model;

namespace XBuff.Text;

public static class XBuffTextWriter
{
    public static string Write(XBuffDocument document, bool indented = true)
    {
        var sb = new StringBuilder();

        // 1. Dictionary Header
        var keyToId = new Dictionary<string, int>(document.Dictionary.Count, StringComparer.Ordinal);
        if (document.Dictionary.Count > 0)
        {
            sb.Append("#K[");
            for (int i = 0; i < document.Dictionary.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(document.Dictionary[i]);
                keyToId[document.Dictionary[i]] = i;
            }
            sb.Append("];");
            if (indented) sb.AppendLine();
        }

        // 2. Body
        WriteValue(sb, document.Root, keyToId, indented, 0);

        return sb.ToString();
    }

    private static void WriteValue(StringBuilder sb, XBuffElement element, Dictionary<string, int> keyToId, bool indented, int indentLevel)
    {
        switch (element.Kind)
        {
            case XBuffValueKind.Null:
                sb.Append("null");
                break;

            case XBuffValueKind.Boolean:
                sb.Append(element.GetBoolean() ? "true" : "false");
                break;

            case XBuffValueKind.Integer:
                sb.Append(element.GetInt64());
                break;

            case XBuffValueKind.Float:
                sb.Append(element.GetDouble().ToString("G17"));
                break;

            case XBuffValueKind.String:
                sb.Append('"');
                EscapeString(sb, element.GetString());
                sb.Append('"');
                break;

            case XBuffValueKind.Timestamp:
                sb.Append('@');
                sb.Append(element.GetDateTimeUtc().ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ"));
                break;

            case XBuffValueKind.Bytes:
                sb.Append("hex\"");
                sb.Append(Convert.ToHexString(element.GetBytes()));
                sb.Append('"');
                break;

            case XBuffValueKind.Uuid:
                sb.Append("uuid\"");
                sb.Append(element.GetGuid().ToString());
                sb.Append('"');
                break;

            case XBuffValueKind.Array:
                var arr = element.EnumerateArray();
                sb.Append('[');
                for (int i = 0; i < arr.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    WriteValue(sb, arr[i], keyToId, indented, indentLevel);
                }
                sb.Append(']');
                break;

            case XBuffValueKind.Object:
                var obj = element.EnumerateObject();
                sb.Append('{');
                if (indented && obj.Count > 0) sb.AppendLine();

                int idx = 0;
                foreach (var (key, val) in obj)
                {
                    if (indented) sb.Append(new string(' ', (indentLevel + 1) * 2));

                    if (keyToId.TryGetValue(key, out int id))
                    {
                        sb.Append('#');
                        sb.Append(id);
                    }
                    else
                    {
                        sb.Append('"');
                        EscapeString(sb, key);
                        sb.Append('"');
                    }

                    sb.Append(": ");
                    WriteValue(sb, val, keyToId, indented, indentLevel + 1);

                    if (++idx < obj.Count) sb.Append(',');
                    if (indented) sb.AppendLine();
                }

                if (indented && obj.Count > 0) sb.Append(new string(' ', indentLevel * 2));
                sb.Append('}');
                break;

            case XBuffValueKind.TabularArray:
                var tab = element.GetTabularData();
                sb.Append("#T[");
                for (int c = 0; c < tab.Columns.Count; c++)
                {
                    if (c > 0) sb.Append(',');
                    if (keyToId.TryGetValue(tab.Columns[c], out int id))
                    {
                        sb.Append('#').Append(id);
                    }
                    else
                    {
                        sb.Append('"').Append(tab.Columns[c]).Append('"');
                    }
                }
                sb.Append("]#[");
                if (indented && tab.Rows.Count > 0) sb.AppendLine();

                for (int r = 0; r < tab.Rows.Count; r++)
                {
                    if (indented) sb.Append(new string(' ', (indentLevel + 1) * 2));
                    var row = tab.Rows[r];
                    for (int c = 0; c < tab.Columns.Count; c++)
                    {
                        if (c > 0) sb.Append(", ");
                        var cellVal = c < row.Count ? row[c] : XBuffElement.Null;
                        WriteValue(sb, cellVal, keyToId, indented, indentLevel + 1);
                    }

                    if (r < tab.Rows.Count - 1) sb.Append(';');
                    if (indented) sb.AppendLine();
                }

                if (indented && tab.Rows.Count > 0) sb.Append(new string(' ', indentLevel * 2));
                sb.Append(']');
                break;
        }
    }

    private static void EscapeString(StringBuilder sb, string str)
    {
        foreach (char c in str)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '\"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32)
                    {
                        sb.Append($"\\u{(int)c:x4}");
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }
    }
}
