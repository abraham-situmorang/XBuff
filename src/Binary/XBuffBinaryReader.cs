using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using XBuff.Buffers;
using XBuff.Constants;
using XBuff.Exceptions;
using XBuff.Model;

namespace XBuff.Binary;

public static class XBuffBinaryReader
{
    public static XBuffDocument Read(ReadOnlySpan<byte> buffer)
    {
        if (buffer.Length < 6)
        {
            throw new UnexpectedEndOfStreamException("Buffer is smaller than the minimum 6-byte XBuff header.");
        }

        // 1. Header Validation
        if (!buffer[..4].SequenceEqual(XBuffConstants.MagicBytes))
        {
            throw new InvalidMagicException();
        }

        byte version = buffer[4];
        if (version != XBuffConstants.CurrentVersion)
        {
            throw new UnsupportedVersionException(version);
        }

        byte flags = buffer[5];
        bool isCompressed = (flags & (byte)XBuffConstants.HeaderFlags.Compressed) != 0;

        ReadOnlySpan<byte> bodySpan = buffer[6..];

        byte[]? decompressedBuffer = null;
        if (isCompressed)
        {
            using var inputStream = new MemoryStream(bodySpan.ToArray());
            using var brotli = new BrotliStream(inputStream, CompressionMode.Decompress);
            using var outputStream = new MemoryStream();
            brotli.CopyTo(outputStream);
            decompressedBuffer = outputStream.ToArray();
            bodySpan = decompressedBuffer;
        }

        // 2. Dictionary Block
        ulong dictCount = Varint.ReadUnsigned(ref bodySpan);
        if (dictCount > (ulong)bodySpan.Length)
        {
            throw new MalformedDataException($"Unreasonable dictionary count: {dictCount}.");
        }

        var dictionary = new string[dictCount];
        for (ulong i = 0; i < dictCount; i++)
        {
            ulong strLen = Varint.ReadUnsigned(ref bodySpan);
            if ((ulong)bodySpan.Length < strLen)
            {
                throw new UnexpectedEndOfStreamException($"Truncated dictionary string at index {i}.");
            }

            dictionary[i] = Encoding.UTF8.GetString(bodySpan[..(int)strLen]);
            bodySpan = bodySpan[(int)strLen..];
        }

        // 3. Payload Root Value
        XBuffElement root = ReadValue(ref bodySpan, dictionary, 0);

        return new XBuffDocument(root, dictionary);
    }

    private static XBuffElement ReadValue(ref ReadOnlySpan<byte> buffer, string[] dictionary, int depth)
    {
        if (depth > XBuffConstants.MaxRecursionDepth)
        {
            throw new InvalidOperationException($"Exceeded maximum recursion depth of {XBuffConstants.MaxRecursionDepth}.");
        }

        if (buffer.IsEmpty)
        {
            throw new UnexpectedEndOfStreamException("Expected value tag but reached end of buffer.");
        }

        byte tag = buffer[0];
        buffer = buffer[1..];

        // 1. FixInt (0x00 - 0x7F)
        if (tag <= XBuffTag.FixIntMax)
        {
            return XBuffElement.FromInt64(tag);
        }

        // 2. Negative FixInt (0xE0 - 0xFF)
        if (tag >= XBuffTag.NegativeFixIntMin)
        {
            return XBuffElement.FromInt64((sbyte)tag);
        }

        // 3. FixStr (0x80 - 0x8F)
        if (tag >= XBuffTag.FixStrBase && tag <= XBuffTag.FixStrMax)
        {
            int len = tag & XBuffTag.FixStrMask;
            return ReadStringPayload(ref buffer, len);
        }

        // 4. FixArray (0x90 - 0x9F)
        if (tag >= XBuffTag.FixArrayBase && tag <= XBuffTag.FixArrayMax)
        {
            int count = tag & XBuffTag.FixArrayMask;
            return ReadArrayPayload(ref buffer, dictionary, count, depth);
        }

        // 5. FixMap (0xA0 - 0xAF)
        if (tag >= XBuffTag.FixMapBase && tag <= XBuffTag.FixMapMax)
        {
            int count = tag & XBuffTag.FixMapMask;
            return ReadMapPayload(ref buffer, dictionary, count, depth);
        }

        // 6. Explicit Tags
        switch (tag)
        {
            case XBuffTag.Null:
                return XBuffElement.Null;

            case XBuffTag.False:
                return XBuffElement.False;

            case XBuffTag.True:
                return XBuffElement.True;

            case XBuffTag.UInt8:
                EnsureLength(buffer, 1);
                byte u8 = buffer[0];
                buffer = buffer[1..];
                return XBuffElement.FromInt64(u8);

            case XBuffTag.UInt16:
                EnsureLength(buffer, 2);
                ushort u16 = BinaryPrimitives.ReadUInt16LittleEndian(buffer);
                buffer = buffer[2..];
                return XBuffElement.FromInt64(u16);

            case XBuffTag.UInt32:
                EnsureLength(buffer, 4);
                uint u32 = BinaryPrimitives.ReadUInt32LittleEndian(buffer);
                buffer = buffer[4..];
                return XBuffElement.FromInt64(u32);

            case XBuffTag.UInt64:
                EnsureLength(buffer, 8);
                ulong u64 = BinaryPrimitives.ReadUInt64LittleEndian(buffer);
                buffer = buffer[8..];
                return XBuffElement.FromInt64(checked((long)u64));

            case XBuffTag.Int8:
                EnsureLength(buffer, 1);
                sbyte i8 = (sbyte)buffer[0];
                buffer = buffer[1..];
                return XBuffElement.FromInt64(i8);

            case XBuffTag.Int16:
                EnsureLength(buffer, 2);
                short i16 = BinaryPrimitives.ReadInt16LittleEndian(buffer);
                buffer = buffer[2..];
                return XBuffElement.FromInt64(i16);

            case XBuffTag.Int32:
                EnsureLength(buffer, 4);
                int i32 = BinaryPrimitives.ReadInt32LittleEndian(buffer);
                buffer = buffer[4..];
                return XBuffElement.FromInt64(i32);

            case XBuffTag.Int64:
                EnsureLength(buffer, 8);
                long i64 = BinaryPrimitives.ReadInt64LittleEndian(buffer);
                buffer = buffer[8..];
                return XBuffElement.FromInt64(i64);

            case XBuffTag.Float32:
                EnsureLength(buffer, 4);
                float f32 = BinaryPrimitives.ReadSingleLittleEndian(buffer);
                buffer = buffer[4..];
                return XBuffElement.FromSingle(f32);

            case XBuffTag.Float64:
                EnsureLength(buffer, 8);
                double f64 = BinaryPrimitives.ReadDoubleLittleEndian(buffer);
                buffer = buffer[8..];
                return XBuffElement.FromDouble(f64);

            case XBuffTag.Str8:
                EnsureLength(buffer, 1);
                int strLen8 = buffer[0];
                buffer = buffer[1..];
                return ReadStringPayload(ref buffer, strLen8);

            case XBuffTag.Str16:
                EnsureLength(buffer, 2);
                int strLen16 = BinaryPrimitives.ReadUInt16LittleEndian(buffer);
                buffer = buffer[2..];
                return ReadStringPayload(ref buffer, strLen16);

            case XBuffTag.Str32:
                EnsureLength(buffer, 4);
                int strLen32 = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(buffer));
                buffer = buffer[4..];
                return ReadStringPayload(ref buffer, strLen32);

            case XBuffTag.Bin8:
                EnsureLength(buffer, 1);
                int binLen8 = buffer[0];
                buffer = buffer[1..];
                return ReadBytesPayload(ref buffer, binLen8);

            case XBuffTag.Bin16:
                EnsureLength(buffer, 2);
                int binLen16 = BinaryPrimitives.ReadUInt16LittleEndian(buffer);
                buffer = buffer[2..];
                return ReadBytesPayload(ref buffer, binLen16);

            case XBuffTag.Bin32:
                EnsureLength(buffer, 4);
                int binLen32 = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(buffer));
                buffer = buffer[4..];
                return ReadBytesPayload(ref buffer, binLen32);

            case XBuffTag.Timestamp:
                EnsureLength(buffer, 8);
                long epochMicros = BinaryPrimitives.ReadInt64LittleEndian(buffer);
                buffer = buffer[8..];
                return XBuffElement.FromTimestampMicros(epochMicros);

            case XBuffTag.Uuid:
                EnsureLength(buffer, 16);
                var guid = new Guid(buffer[..16]);
                buffer = buffer[16..];
                return XBuffElement.FromGuid(guid);

            case XBuffTag.Array16:
                EnsureLength(buffer, 2);
                int arrCount16 = BinaryPrimitives.ReadUInt16LittleEndian(buffer);
                buffer = buffer[2..];
                return ReadArrayPayload(ref buffer, dictionary, arrCount16, depth);

            case XBuffTag.Array32:
                EnsureLength(buffer, 4);
                int arrCount32 = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(buffer));
                buffer = buffer[4..];
                return ReadArrayPayload(ref buffer, dictionary, arrCount32, depth);

            case XBuffTag.Map16:
                EnsureLength(buffer, 2);
                int mapCount16 = BinaryPrimitives.ReadUInt16LittleEndian(buffer);
                buffer = buffer[2..];
                return ReadMapPayload(ref buffer, dictionary, mapCount16, depth);

            case XBuffTag.Map32:
                EnsureLength(buffer, 4);
                int mapCount32 = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(buffer));
                buffer = buffer[4..];
                return ReadMapPayload(ref buffer, dictionary, mapCount32, depth);

            case XBuffTag.TabularArray:
                ulong colCount = Varint.ReadUnsigned(ref buffer);
                var cols = new string[colCount];
                for (ulong c = 0; c < colCount; c++)
                {
                    ulong keyId = Varint.ReadUnsigned(ref buffer);
                    if (keyId >= (ulong)dictionary.Length)
                    {
                        throw new KeyIndexOutOfBoundsException(keyId, dictionary.Length);
                    }
                    cols[c] = dictionary[keyId];
                }

                ulong rowCount = Varint.ReadUnsigned(ref buffer);
                var rows = new List<IReadOnlyList<XBuffElement>>((int)rowCount);
                for (ulong r = 0; r < rowCount; r++)
                {
                    var row = new XBuffElement[colCount];
                    for (ulong c = 0; c < colCount; c++)
                    {
                        row[c] = ReadValue(ref buffer, dictionary, depth + 1);
                    }
                    rows.Add(row);
                }
                return XBuffElement.FromTabular(cols, rows);

            default:
                throw new MalformedDataException($"Unrecognized XBuff opcode tag: 0x{tag:X2}.");
        }
    }

    private static XBuffElement ReadStringPayload(ref ReadOnlySpan<byte> buffer, int length)
    {
        EnsureLength(buffer, length);
        string str = length == 0 ? string.Empty : Encoding.UTF8.GetString(buffer[..length]);
        buffer = buffer[length..];
        return XBuffElement.FromString(str);
    }

    private static XBuffElement ReadBytesPayload(ref ReadOnlySpan<byte> buffer, int length)
    {
        EnsureLength(buffer, length);
        byte[] bytes = buffer[..length].ToArray();
        buffer = buffer[length..];
        return XBuffElement.FromBytes(bytes);
    }

    private static XBuffElement ReadArrayPayload(ref ReadOnlySpan<byte> buffer, string[] dictionary, int count, int depth)
    {
        var elements = new List<XBuffElement>(count);
        for (int i = 0; i < count; i++)
        {
            elements.Add(ReadValue(ref buffer, dictionary, depth + 1));
        }
        return XBuffElement.FromArray(elements);
    }

    private static XBuffElement ReadMapPayload(ref ReadOnlySpan<byte> buffer, string[] dictionary, int count, int depth)
    {
        var dict = new Dictionary<string, XBuffElement>(count, StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            ulong keyId = Varint.ReadUnsigned(ref buffer);
            if (keyId >= (ulong)dictionary.Length)
            {
                throw new KeyIndexOutOfBoundsException(keyId, dictionary.Length);
            }

            string key = dictionary[keyId];
            XBuffElement val = ReadValue(ref buffer, dictionary, depth + 1);
            dict[key] = val;
        }
        return XBuffElement.FromObject(dict);
    }

    private static void EnsureLength(ReadOnlySpan<byte> buffer, int required)
    {
        if (buffer.Length < required)
        {
            throw new UnexpectedEndOfStreamException($"Expected at least {required} bytes, but only {buffer.Length} remain.");
        }
    }
}
