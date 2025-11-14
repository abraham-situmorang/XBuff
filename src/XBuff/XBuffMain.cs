using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using XBuff.XBuff.Core;
using XBuff.XBuff.Types;

namespace XBuff
{
    public static class XBuffEngine
    {
        public static string ToXBuffText(this IEnumerable<Dictionary<string, object>> data)
        {
            var writer = new XBuffWriter();
            var xbuffData = data.Select(r => r.ToDictionary(
                kv => kv.Key,
                kv => new XBuffValue(kv.Value)));

            return writer.WriteTextMode(xbuffData);
        }

        public static byte[] ToXBuffBinary(this IEnumerable<Dictionary<string, object>> data)
        {
            var writer = new XBuffWriter();
            var xbuffData = data.Select(r => r.ToDictionary(
                kv => kv.Key,
                kv => new XBuffValue(kv.Value)));

            return writer.WriteBinaryMode(xbuffData);
        }

        public static List<Dictionary<string, object>> FromXBuffText(string data)
        {
            var reader = new XBuffReader();
            var result = reader.ReadTextMode(data);

            return result.Select(r => r.ToDictionary(
                kv => kv.Key,
                kv => kv.Value.Value ?? null!)).ToList();
        }

        public static List<Dictionary<string, object>> FromXBuffBinary(byte[] data)
        {
            var reader = new XBuffReader();
            var result = reader.ReadBinaryMode(data);

            return result.Select(r => r.ToDictionary(
                kv => kv.Key,
                kv => kv.Value.Value ?? null!)).ToList();
        }
    }

}
