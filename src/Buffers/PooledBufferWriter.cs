using System.Buffers;

namespace XBuff.Buffers;

public sealed class PooledBufferWriter : IBufferWriter<byte>, IDisposable
{
    private byte[] _buffer;
    private int _index;
    private const int DefaultInitialCapacity = 256;

    public PooledBufferWriter(int initialCapacity = DefaultInitialCapacity)
    {
        _buffer = ArrayPool<byte>.Shared.Rent(Math.Max(initialCapacity, DefaultInitialCapacity));
        _index = 0;
    }

    public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _index);
    public ReadOnlyMemory<byte> WrittenMemory => _buffer.AsMemory(0, _index);
    public int WrittenCount => _index;
    public int Capacity => _buffer.Length;

    public void Clear()
    {
        _index = 0;
    }

    public void Advance(int count)
    {
        if (count < 0 || _index + count > _buffer.Length)
            throw new ArgumentOutOfRangeException(nameof(count));
        _index += count;
    }

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        CheckAndResizeBuffer(sizeHint);
        return _buffer.AsMemory(_index);
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        CheckAndResizeBuffer(sizeHint);
        return _buffer.AsSpan(_index);
    }

    public byte[] ToArray()
    {
        return WrittenSpan.ToArray();
    }

    private void CheckAndResizeBuffer(int sizeHint)
    {
        if (sizeHint <= 0) sizeHint = 1;

        if (sizeHint > _buffer.Length - _index)
        {
            int currentLength = _buffer.Length;
            int growBy = Math.Max(sizeHint, currentLength);
            int newSize = currentLength + growBy;

            byte[] newBuffer = ArrayPool<byte>.Shared.Rent(newSize);
            _buffer.AsSpan(0, _index).CopyTo(newBuffer);
            ArrayPool<byte>.Shared.Return(_buffer);
            _buffer = newBuffer;
        }
    }

    public void Dispose()
    {
        if (_buffer != null)
        {
            ArrayPool<byte>.Shared.Return(_buffer);
            _buffer = null!;
            _index = 0;
        }
    }
}
