using System.Collections;
using System.Text.Json;

namespace XBuff.Model;

public readonly struct XBuffElement : IEquatable<XBuffElement>
{
    private readonly object? _value;

    public XBuffValueKind Kind { get; }

    internal XBuffElement(XBuffValueKind kind, object? value)
    {
        Kind = kind;
        _value = value;
    }

    public static XBuffElement Null => new(XBuffValueKind.Null, null);
    public static XBuffElement True => new(XBuffValueKind.Boolean, true);
    public static XBuffElement False => new(XBuffValueKind.Boolean, false);

    public static XBuffElement FromBoolean(bool value) => value ? True : False;
    public static XBuffElement FromInt64(long value) => new(XBuffValueKind.Integer, value);
    public static XBuffElement FromDouble(double value) => new(XBuffValueKind.Float, value);
    public static XBuffElement FromSingle(float value) => new(XBuffValueKind.Float, (double)value);
    public static XBuffElement FromString(string value) => new(XBuffValueKind.String, value ?? string.Empty);
    public static XBuffElement FromBytes(byte[] value) => new(XBuffValueKind.Bytes, value ?? Array.Empty<byte>());
    public static XBuffElement FromTimestamp(DateTime utcDateTime) => new(XBuffValueKind.Timestamp, utcDateTime.ToUniversalTime());
    public static XBuffElement FromTimestampMicros(long microseconds) => new(XBuffValueKind.Timestamp, DateTimeOffset.FromUnixTimeMilliseconds(microseconds / 1000).UtcDateTime);
    public static XBuffElement FromGuid(Guid value) => new(XBuffValueKind.Uuid, value);

    public static XBuffElement FromArray(IReadOnlyList<XBuffElement> elements) 
        => new(XBuffValueKind.Array, elements ?? Array.Empty<XBuffElement>());

    public static XBuffElement FromObject(IReadOnlyDictionary<string, XBuffElement> properties) 
        => new(XBuffValueKind.Object, properties ?? new Dictionary<string, XBuffElement>());

    public static XBuffElement FromTabular(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<XBuffElement>> rows)
        => new(XBuffValueKind.TabularArray, new TabularData(columns, rows));

    public bool GetBoolean()
    {
        if (Kind != XBuffValueKind.Boolean) throw new InvalidOperationException($"Cannot read {Kind} as Boolean.");
        return (bool)_value!;
    }

    public long GetInt64()
    {
        if (Kind != XBuffValueKind.Integer) throw new InvalidOperationException($"Cannot read {Kind} as Integer.");
        return (long)_value!;
    }

    public int GetInt32() => checked((int)GetInt64());

    public double GetDouble()
    {
        if (Kind == XBuffValueKind.Float) return (double)_value!;
        if (Kind == XBuffValueKind.Integer) return (long)_value!;
        throw new InvalidOperationException($"Cannot read {Kind} as Double.");
    }

    public float GetSingle() => (float)GetDouble();

    public string GetString()
    {
        if (Kind == XBuffValueKind.Null) return string.Empty;
        if (Kind != XBuffValueKind.String) throw new InvalidOperationException($"Cannot read {Kind} as String.");
        return (string)_value!;
    }

    public byte[] GetBytes()
    {
        if (Kind != XBuffValueKind.Bytes) throw new InvalidOperationException($"Cannot read {Kind} as Bytes.");
        return (byte[])_value!;
    }

    public DateTime GetDateTimeUtc()
    {
        if (Kind != XBuffValueKind.Timestamp) throw new InvalidOperationException($"Cannot read {Kind} as DateTime.");
        return (DateTime)_value!;
    }

    public Guid GetGuid()
    {
        if (Kind != XBuffValueKind.Uuid) throw new InvalidOperationException($"Cannot read {Kind} as Guid.");
        return (Guid)_value!;
    }

    public int GetArrayLength()
    {
        if (Kind == XBuffValueKind.Array) return ((IReadOnlyList<XBuffElement>)_value!).Count;
        if (Kind == XBuffValueKind.TabularArray) return ((TabularData)_value!).Rows.Count;
        throw new InvalidOperationException($"Cannot get array length of {Kind}.");
    }

    public IReadOnlyList<XBuffElement> EnumerateArray()
    {
        if (Kind == XBuffValueKind.Array)
        {
            return (IReadOnlyList<XBuffElement>)_value!;
        }

        if (Kind == XBuffValueKind.TabularArray)
        {
            // Materialize rows as objects for unified consumption
            var tab = (TabularData)_value!;
            var list = new List<XBuffElement>(tab.Rows.Count);
            foreach (var row in tab.Rows)
            {
                var dict = new Dictionary<string, XBuffElement>(tab.Columns.Count);
                for (int c = 0; c < tab.Columns.Count && c < row.Count; c++)
                {
                    dict[tab.Columns[c]] = row[c];
                }
                list.Add(FromObject(dict));
            }
            return list;
        }

        throw new InvalidOperationException($"Cannot enumerate {Kind} as Array.");
    }

    public IReadOnlyDictionary<string, XBuffElement> EnumerateObject()
    {
        if (Kind != XBuffValueKind.Object) throw new InvalidOperationException($"Cannot enumerate {Kind} as Object.");
        return (IReadOnlyDictionary<string, XBuffElement>)_value!;
    }

    public TabularData GetTabularData()
    {
        if (Kind != XBuffValueKind.TabularArray) throw new InvalidOperationException($"Element is not TabularArray, but {Kind}.");
        return (TabularData)_value!;
    }

    public XBuffElement this[string propertyName]
    {
        get
        {
            if (Kind == XBuffValueKind.Object)
            {
                var dict = (IReadOnlyDictionary<string, XBuffElement>)_value!;
                return dict.TryGetValue(propertyName, out var element) ? element : Null;
            }
            throw new InvalidOperationException($"Cannot index {Kind} with string property name.");
        }
    }

    public XBuffElement this[int index]
    {
        get
        {
            if (Kind == XBuffValueKind.Array)
            {
                var list = (IReadOnlyList<XBuffElement>)_value!;
                return list[index];
            }
            if (Kind == XBuffValueKind.TabularArray)
            {
                return EnumerateArray()[index];
            }
            throw new InvalidOperationException($"Cannot index {Kind} with numeric index.");
        }
    }

    public override string ToString() => Kind switch
    {
        XBuffValueKind.Null => "null",
        XBuffValueKind.Boolean => GetBoolean() ? "true" : "false",
        XBuffValueKind.Integer => GetInt64().ToString(),
        XBuffValueKind.Float => GetDouble().ToString("G17"),
        XBuffValueKind.String => $"\"{GetString()}\"",
        XBuffValueKind.Bytes => $"<bytes: {GetBytes().Length}>",
        XBuffValueKind.Timestamp => $"@{GetDateTimeUtc():O}",
        XBuffValueKind.Uuid => GetGuid().ToString(),
        XBuffValueKind.Array => $"[Array: {GetArrayLength()}]",
        XBuffValueKind.Object => $"[Object: {EnumerateObject().Count}]",
        XBuffValueKind.TabularArray => $"[TabularArray: {GetArrayLength()} rows]",
        _ => "unknown"
    };

    public bool Equals(XBuffElement other)
    {
        if (Kind != other.Kind) return false;
        return Kind switch
        {
            XBuffValueKind.Null => true,
            XBuffValueKind.Boolean => GetBoolean() == other.GetBoolean(),
            XBuffValueKind.Integer => GetInt64() == other.GetInt64(),
            XBuffValueKind.Float => Math.Abs(GetDouble() - other.GetDouble()) < double.Epsilon,
            XBuffValueKind.String => GetString() == other.GetString(),
            XBuffValueKind.Bytes => GetBytes().SequenceEqual(other.GetBytes()),
            XBuffValueKind.Timestamp => GetDateTimeUtc() == other.GetDateTimeUtc(),
            XBuffValueKind.Uuid => GetGuid() == other.GetGuid(),
            _ => ReferenceEquals(_value, other._value)
        };
    }

    public override bool Equals(object? obj) => obj is XBuffElement other && Equals(other);
    public override int GetHashCode() => HashCode.Combine((int)Kind, _value);

    public static bool operator ==(XBuffElement left, XBuffElement right) => left.Equals(right);
    public static bool operator !=(XBuffElement left, XBuffElement right) => !left.Equals(right);
}

public sealed record TabularData(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<XBuffElement>> Rows);
