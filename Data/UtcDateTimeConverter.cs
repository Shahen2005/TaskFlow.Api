using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TaskFlow.Api.Data;

/// <summary>
/// All dates are stored in UTC. SQL Server's datetime2 keeps no time zone, so values read back
/// would get DateTimeKind.Unspecified and be serialized without the "Z" suffix.
/// </summary>
public class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(
            v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
    {
    }
}
