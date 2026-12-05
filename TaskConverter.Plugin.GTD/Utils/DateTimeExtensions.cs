using Ical.Net.DataTypes;
using NodaTime;

namespace TaskConverter.Plugin.GTD.Utils
{
    public static class DateTimeExtensions
    {
        public static LocalDateTime GetLocalDateTime(this CalDateTime dateTime, DateTimeZone timeZone)
        {
            // A floating wall time is already the answer; the detour via an instant would move one
            // that falls into a DST gap.
            if (dateTime.IsFloating)
                return LocalDateTime.FromDateTime(dateTime.Value);

            return dateTime.GetInstant(timeZone).InZone(timeZone).LocalDateTime;
        }

        /// <param name="timeZone">Zone for floating and date-only values, which RFC 5545 defines as
        /// local time of the viewer; UTC and TZID values carry their own zone.</param>
        public static Instant GetInstant(this CalDateTime dateTime, DateTimeZone timeZone)
        {
            if (dateTime.IsFloating)
                return LocalDateTime.FromDateTime(dateTime.Value).InZoneLeniently(timeZone).ToInstant();

            // Value has DateTimeKind.Unspecified even for UTC; anything that reads it as local time
            // (new DateTimeOffset, ToUniversalTime) shifts by the machine's offset. AsUtc honours the TZID.
            return Instant.FromDateTimeUtc(dateTime.AsUtc);
        }

        public static CalDateTime GetCalDateTime(this LocalDateTime localDateTime, DateTimeZone timeZone)
        {
            return new CalDateTime(localDateTime.InZoneLeniently(timeZone).ToDateTimeUtc(), "UTC");
        }

        public static CalDateTime? GetCalDateTime(this LocalDateTime? localDateTime, DateTimeZone timeZone)
        {
            return localDateTime.HasValue ? localDateTime.Value.GetCalDateTime(timeZone) : null;
        }

        public static CalDateTime GetCurrentDateTime(DateTimeZone timeZone)
        {
            return new CalDateTime(SystemClock.Instance.GetCurrentInstant().InZone(timeZone).ToDateTimeUtc(), "UTC");
        }
    }
}
