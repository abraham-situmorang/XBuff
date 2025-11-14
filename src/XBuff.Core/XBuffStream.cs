using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using XBuff.XBuff.Types;

namespace XBuff.Core
{
    public class XBuffStream : IDisposable
    {
        private readonly Stream _baseStream;
        private readonly bool _leaveOpen;
        private readonly XBuffTokens _tokens;

        public XBuffStream(Stream baseStream, bool leaveOpen = false)
        {
            _baseStream = baseStream;
            _leaveOpen = leaveOpen;
            _tokens = new XBuffTokens();
        }

        public async Task WriteRecordAsync(Dictionary<string, XBuffValue> record)
        {
            using var writer = new BinaryWriter(_baseStream, Encoding.UTF8, leaveOpen: true);

            writer.Write(record.Count);
            foreach (var (key, value) in record)
            {
                var token = _tokens.GetOrCreateToken(key);
                writer.Write(token);
                WriteValue(writer, value);
            }

            await _baseStream.FlushAsync();
        }

        public async IAsyncEnumerable<Dictionary<string, XBuffValue>> ReadRecordsAsync()
        {
            using var reader = new BinaryReader(_baseStream, Encoding.UTF8, leaveOpen: true);

            while (_baseStream.Position < _baseStream.Length)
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

                yield return record;
                await Task.Yield(); // Prevent blocking
            }
        }

        private void WriteValue(BinaryWriter writer, XBuffValue value)
        {
            // Same implementation as XBuffWriter
            writer.Write((byte)value.Type);
            // ... rest of value writing logic
        }

        private XBuffValue ReadValue(BinaryReader reader)
        {
            // Same implementation as XBuffReader  
            var type = (XBuffValueType)reader.ReadByte();
            // ... rest of value reading logic
            return default; // simplified
        }

        public void Dispose()
        {
            if (!_leaveOpen)
                _baseStream?.Dispose();
        }
    }

}
