using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace XBuff.Types
{
    public static class XBuffDateTime
    {
        public static string ToXBuffDate(this DateOnly date)
            => date.ToString("yyyy-MM-dd");

        public static string ToXBuffDateTime(this DateTime dateTime)
            => dateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");

        public static DateOnly ParseXBuffDate(string dateString)
            => DateOnly.Parse(dateString);

        public static DateTime ParseXBuffDateTime(string dateTimeString)
            => DateTime.Parse(dateTimeString);

        public static bool TryParseXBuffDate(string dateString, out DateOnly date)
            => DateOnly.TryParse(dateString, out date);

        public static bool TryParseXBuffDateTime(string dateTimeString, out DateTime dateTime)
            => DateTime.TryParse(dateTimeString, out dateTime);

        public static bool IsXBuffDate(string value)
            => DateOnly.TryParse(value, out _);

        public static bool IsXBuffDateTime(string value)
            => DateTime.TryParse(value, out _);
    }

}
