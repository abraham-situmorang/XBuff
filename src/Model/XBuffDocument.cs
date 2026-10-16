namespace XBuff.Model;

public sealed class XBuffDocument
{
    public XBuffElement Root { get; }
    public IReadOnlyList<string> Dictionary { get; }

    public XBuffDocument(XBuffElement root, IReadOnlyList<string> dictionary)
    {
        Root = root;
        Dictionary = dictionary ?? Array.Empty<string>();
    }

    public static XBuffDocument Create(XBuffElement root)
    {
        var dictBuilder = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        CollectKeys(root, dictBuilder, seen);

        return new XBuffDocument(root, dictBuilder);
    }

    private static void CollectKeys(XBuffElement element, List<string> keys, HashSet<string> seen)
    {
        switch (element.Kind)
        {
            case XBuffValueKind.Object:
                foreach (var (key, val) in element.EnumerateObject())
                {
                    if (seen.Add(key))
                    {
                        keys.Add(key);
                    }
                    CollectKeys(val, keys, seen);
                }
                break;

            case XBuffValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    CollectKeys(item, keys, seen);
                }
                break;

            case XBuffValueKind.TabularArray:
                var tab = element.GetTabularData();
                foreach (var col in tab.Columns)
                {
                    if (seen.Add(col))
                    {
                        keys.Add(col);
                    }
                }
                foreach (var row in tab.Rows)
                {
                    foreach (var val in row)
                    {
                        CollectKeys(val, keys, seen);
                    }
                }
                break;
        }
    }
}
