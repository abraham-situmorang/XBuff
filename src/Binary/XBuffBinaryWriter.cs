using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using XBuff.Buffers;
using XBuff.Constants;
using XBuff.Model;

namespace XBuff.Binary;

public static class XBuffBinaryWriter
{
    public static byte[] Write(XBuffDocument document, bool compress = false)
    {
        using var pooledWriter = new PooledBufferWriter();
        Write(pooledWriter, document, compress);
        return pooledWriter.ToArray();
    }

    public static void Write(IBufferWriter<byte> output, XBuffDocument document, bool compress = false)
    {
        // 1. Header Frame (6 bytes)
        Span<byte> header = output.GetSpan(6);
        XBuffConstants.MagicBytes.CopyTo(header);
        header[4] = XBuffConstants.CurrentVersion;
        header[5] = compress ? (byte)XBuffConstants.HeaderFlags.Compressed : (byte)0x00;
        output.Advance(6);

        // If compression is requested, write payload to temp buffer then compress
        if (compress)
        {
            using var uncompressed = new PooledBufferWriter();
            WriteBody(uncompressed, document);
            
            using var msCompressed = new MemoryStream();
            using (var brotli = new BrotliStream(msCompressed, CompressionLevel.Fastest, leaveOpen: true))
            {
                brotli.Write(uncompressed.WrittenSpan);
            }
            byte[] compBytes = msCompressed.ToArray();
            output.Write(compBytes);
        }
        else
        {
            WriteBody(output, document);
        }
    }

    private static void WriteBody(IBufferWriter<byte> writer, XBuffDocument document)
    {
        // 2. Dictionary Block
        var keyToId = new Dictionary<string, ulong>(document.Dictionary.Count, StringComparer.Ordinal);
        Varint.WriteUnsigned(writer, (ulong)document.Dictionary.Count);

        for (int i = 0; i < document.Dictionary.Count; i++)
        {
            string key = document.Dictionary[i];
            keyToId[key] = (ulong)i;

            int byteCount = Encoding.UTF8.GetByteCount(key);
            Varint.WriteUnsigned(writer, (ulong)byteCount);

            Span<byte> keySpan = writer.GetSpan(byteCount);
            Encoding.UTF8.GetBytes(key, keySpan);
            writer.Advance(byteCount);
        }

        // 3. Payload Root Value
        WriteValue(writer, document.Root, keyToId, 0);
    }

    private static void WriteValue(IBufferWriter<byte> writer, XBuffElement element, Dictionary<string, ulong> keyToId, int depth)
    {
        if (depth > XBuffConstants.MaxRecursionDepth)
        {
            throw new InvalidOperationException($"Exceeded maximum nesting depth of {XBuffConstants.MaxRecursionDepth}.");
        }

        switch (element.Kind)
        {
            case XBuffValueKind.Null:
                WriteByte(writer, XBuffTag.Null);
                break;

            case XBuffValueKind.Boolean:
                WriteByte(writer, element.GetBoolean() ? XBuffTag.True : XBuffTag.False);
                break;

            case XBuffValueKind.Integer:
                WriteInteger(writer, element.GetInt64());
                break;

            case XBuffValueKind.Float:
                WriteByte(writer, XBuffTag.Float64);
                Span<byte> doubleSpan = writer.GetSpan(8);
                BinaryPrimitives.WriteDoubleLittleEndian(doubleSpan, element.GetDouble());
                writer.Advance(8);
                break;

            case XBuffValueKind.String:
                WriteString(writer, element.GetString());
                break;

            case XBuffValueKind.Bytes:
                WriteBytes(writer, element.GetBytes());
                break;

            case XBuffValueKind.Timestamp:
                WriteByte(writer, XBuffTag.Timestamp);
                long epochMicroseconds = (element.GetDateTimeUtc().Ticks - DateTime.UnixEpoch.Ticks) / 10;
                Span<byte> tsSpan = writer.GetSpan(8);
                BinaryPrimitives.WriteInt64LittleEndian(tsSpan, epochMicroseconds);
                writer.Advance(8);
                break;

            case XBuffValueKind.Uuid:
                WriteByte(writer, XBuffTag.Uuid);
                Span<byte> guidSpan = writer.GetSpan(16);
                element.GetGuid().TryWriteBytes(guidSpan);
                writer.Advance(16);
                break;

            case XBuffValueKind.Array:
                var array = element.EnumerateArray();
                int arrLen = array.Count;
                if (arrLen <= 15)
                {
                    WriteByte(writer, (byte)(XBuffTag.FixArrayBase | arrLen));
                }
                else if (arrLen <= ushort.MaxValue)
                {
                    WriteByte(writer, XBuffTag.Array16);
                    Span<byte> lenSpan = writer.GetSpan(2);
                    BinaryPrimitives.WriteUInt16LittleEndian(lenSpan, (ushort)arrLen);
                    writer.Advance(2);
                }
                else
                {
                    WriteByte(writer, XBuffTag.Array32);
                    Span<byte> lenSpan = writer.GetSpan(4);
                    BinaryPrimitives.WriteUInt32LittleEndian(lenSpan, (uint)arrLen);
                    writer.Advance(4);
                }

                for (int i = 0; i < arrLen; i++)
                {
                    WriteValue(writer, array[i], keyToId, depth + 1);
                }
                break;

            case XBuffValueKind.Object:
                var obj = element.EnumerateObject();
                int objCount = obj.Count;
                if (objCount <= 15)
                {
                    WriteByte(writer, (byte)(XBuffTag.FixMapBase | objCount));
                }
                else if (objCount <= ushort.MaxValue)
                {
                    WriteByte(writer, XBuffTag.Map16);
                    Span<byte> lenSpan = writer.GetSpan(2);
                    BinaryPrimitives.WriteUInt16LittleEndian(lenSpan, (ushort)objCount);
                    writer.Advance(2);
                }
                else
                {
                    WriteByte(writer, XBuffTag.Map32);
                    Span<byte> lenSpan = writer.GetSpan(4);
                    BinaryPrimitives.WriteUInt32LittleEndian(lenSpan, (uint)objCount);
                    writer.Advance(4);
                }

                foreach (var (key, val) in obj)
                {
                    ulong keyId = keyToId[key];
                    Varint.WriteUnsigned(writer, keyId);
                    WriteValue(writer, val, keyToId, depth + 1);
                }
                break;

            case XBuffValueKind.TabularArray:
                var tab = element.GetTabularData();
                WriteByte(writer, XBuffTag.TabularArray);

                // Column count + Key IDs
                Varint.WriteUnsigned(writer, (ulong)tab.Columns.Count);
                for (int c = 0; c < tab.Columns.Count; c++)
                {
                    Varint.WriteUnsigned(writer, keyToId[tab.Columns[c]]);
                }

                // Row count
                Varint.WriteUnsigned(writer, (ulong)tab.Rows.Count);

                // Row values
                for (int r = 0; r < tab.Rows.Count; r++)
                {
                    var row = tab.Rows[r];
                    for (int c = 0; c < tab.Columns.Count; c++)
                    {
                        var cellVal = c < row.Count ? row[c] : XBuffElement.Null;
                        WriteValue(writer, cellVal, keyToId, depth + 1);
                    }
                }
                break;
        }
    }

    private static void WriteInteger(IBufferWriter<byte> writer, long value)
    {
        if (value >= 0 && value <= XBuffTag.FixIntMax)
        {
            WriteByte(writer, (byte)value);
        }
        else if (value >= -32 && value < 0)
        {
            WriteByte(writer, (byte)(sbyte)value);
        }
        else if (value >= 0 && value <= byte.MaxValue)
        {
            WriteByte(writer, XBuffTag.UInt8);
            WriteByte(writer, (byte)value);
        }
        else if (value >= 0 && value <= ushort.MaxValue)
        {
            WriteByte(writer, XBuffTag.UInt16);
            Span<byte> span = writer.GetSpan(2);
            BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)value);
            writer.Advance(2);
        }
        else if (value >= 0 && value <= uint.MaxValue)
        {
            WriteByte(writer, XBuffTag.UInt32);
            Span<byte> span = writer.GetSpan(4);
            BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)value);
            writer.Advance(4);
        }
        else if (value >= 0)
        {
            WriteByte(writer, XBuffTag.UInt64);
            Span<byte> span = writer.GetSpan(8);
            BinaryPrimitives.WriteUInt64LittleEndian(span, (ulong)value);
            writer.Advance(8);
        }
        else if (value >= sbyte.MinValue && value <= sbyte.MaxValue)
        {
            WriteByte(writer, XBuffTag.Int8);
            WriteByte(writer, (byte)(sbyte)value);
        }
        else if (value >= short.MinValue && value <= short.MaxValue)
        {
            WriteByte(writer, XBuffTag.Int16);
            Span<byte> span = writer.GetSpan(2);
            BinaryPrimitives.WriteInt16LittleEndian(span, (short)value);
            writer.Advance(2);
        }
        else if (value >= int.MinValue && value <= int.MaxValue)
        {
            WriteByte(writer, XBuffTag.Int32);
            Span<byte> span = writer.GetSpan(4);
            BinaryPrimitives.WriteInt32LittleEndian(span, (int)value);
            writer.Advance(4);
        }
        else
        {
            WriteByte(writer, XBuffTag.Int64);
            Span<byte> span = writer.GetSpan(8);
            BinaryPrimitives.WriteInt64LittleEndian(span, value);
            writer.Advance(8);
        }
    }

    private static void WriteString(IBufferWriter<byte> writer, string value)
    {
        int byteCount = Encoding.UTF8.GetByteCount(value);
        if (byteCount <= 15)
        {
            WriteByte(writer, (byte)(XBuffTag.FixStrBase | byteCount));
        }
        else if (byteCount <= byte.MaxValue)
        {
            WriteByte(writer, XBuffTag.Str8);
            WriteByte(writer, (byte)byteCount);
        }
        else if (byteCount <= ushort.MaxValue)
        {
            WriteByte(writer, XBuffTag.Str16);
            Span<byte> span = writer.GetSpan(2);
            BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)byteCount);
            writer.Advance(2);
        }
        else
        {
            WriteByte(writer, XBuffTag.Str32);
            Span<byte> span = writer.GetSpan(4);
            BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)byteCount);
            writer.Advance(4);
        }

        if (byteCount > 0)
        {
            Span<byte> strSpan = writer.GetSpan(byteCount);
            Encoding.UTF8.GetBytes(value, strSpan);
            writer.Advance(byteCount);
        }
    }

    private static void WriteBytes(IBufferWriter<byte> writer, byte[] bytes)
    {
        int len = bytes.Length;
        if (len <= byte.MaxValue)
        {
            WriteByte(writer, XBuffTag.Bin8);
            WriteByte(writer, (byte)len);
        }
        else if (len <= ushort.MaxValue)
        {
            WriteByte(writer, XBuffTag.Bin16);
            Span<byte> span = writer.GetSpan(2);
            BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)len);
            writer.Advance(2);
        }
        else
        {
            WriteByte(writer, XBuffTag.Bin32);
            Span<byte> span = writer.GetSpan(4);
            BinaryPrimitives.WriteUInt32LittleEndian(span, (uint)len);
            writer.Advance(4);
        }

        if (len > 0)
        {
            writer.Write(bytes);
        }
    }

    private static void WriteByte(IBufferWriter<byte> writer, byte b)
    {
        Span<byte> span = writer.GetSpan(1);
        span[0] = b;
        writer.Advance(1);
    }
}
