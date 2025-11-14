using System;
using System.Collections.Generic;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace XBuff.Core
{
    public static class XBuffCompressor
    {
        public static byte[] Compress(byte[] data, CompressionLevel level = CompressionLevel.Fastest)
        {
            using var output = new MemoryStream();
            using (var compressor = new BrotliStream(output, level, leaveOpen: true))
            {
                compressor.Write(data, 0, data.Length);
            }
            return output.ToArray();
        }

        public static byte[] Decompress(byte[] compressedData)
        {
            using var input = new MemoryStream(compressedData);
            using var decompressor = new BrotliStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            decompressor.CopyTo(output);
            return output.ToArray();
        }

        public static bool IsCompressed(byte[] data)
        {
            // Simple check for Brotli header
            return data.Length >= 2 && data[0] == 0xCE && data[1] == 0xB5;
        }
    }

}
