using System.Buffers;
using XBuff.Exceptions;

namespace XBuff.Buffers;

public static class Varint
{
    public static int WriteUnsigned(Span<byte> buffer, ulong value)
    {
        int bytesWritten = 0;
        do
        {
            byte byteVal = (byte)(value & 0x7F);
            value >>= 7;
            if (value != 0)
            {
                byteVal |= 0x80;
            }

            buffer[bytesWritten++] = byteVal;
        } while (value != 0);

        return bytesWritten;
    }

    public static void WriteUnsigned(IBufferWriter<byte> writer, ulong value)
    {
        Span<byte> span = writer.GetSpan(10);
        int written = WriteUnsigned(span, value);
        writer.Advance(written);
    }

    public static ulong ReadUnsigned(ref ReadOnlySpan<byte> buffer)
    {
        ulong result = 0;
        int shift = 0;
        int bytesRead = 0;

        while (true)
        {
            if (bytesRead >= buffer.Length)
            {
                throw new UnexpectedEndOfStreamException("Incomplete uLEB128 varint encountered.");
            }

            if (bytesRead >= 10)
            {
                throw new MalformedDataException("uLEB128 varint exceeded maximum length of 10 bytes.");
            }

            byte b = buffer[bytesRead++];
            result |= (ulong)(b & 0x7F) << shift;

            if ((b & 0x80) == 0)
            {
                buffer = buffer[bytesRead..];
                return result;
            }

            shift += 7;
        }
    }

    public static ulong ReadUnsigned(Stream stream)
    {
        ulong result = 0;
        int shift = 0;
        int bytesRead = 0;

        while (true)
        {
            int read = stream.ReadByte();
            if (read == -1)
            {
                throw new UnexpectedEndOfStreamException("Incomplete uLEB128 varint in stream.");
            }

            if (++bytesRead > 10)
            {
                throw new MalformedDataException("uLEB128 varint exceeded maximum length of 10 bytes.");
            }

            byte b = (byte)read;
            result |= (ulong)(b & 0x7F) << shift;

            if ((b & 0x80) == 0)
            {
                return result;
            }

            shift += 7;
        }
    }
}
