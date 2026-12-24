namespace LIFT.Services;

// The client workspace currently uses Amman time. Keep day boundaries consistent across recording and reading.
public static class ClientLocalDate
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");
    public static DateOnly From(DateTimeOffset timestamp) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timestamp, Zone).DateTime);
    public static DateOnly Today => From(TimeProvider.System.GetUtcNow());
}
