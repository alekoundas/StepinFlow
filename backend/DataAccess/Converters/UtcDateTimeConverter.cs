using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DataAccess.Converters
{
    /// <summary>SQLite keeps a time without its zone. Every one is saved in UTC, so every one is read back marked as UTC.</summary>
    internal sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
    {
        public UtcDateTimeConverter()
            : base(saved => saved, read => DateTime.SpecifyKind(read, DateTimeKind.Utc))
        {
        }
    }
}
