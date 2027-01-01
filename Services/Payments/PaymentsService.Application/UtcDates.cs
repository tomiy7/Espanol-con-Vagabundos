namespace PaymentsService.Application;

public static class UtcDates
{
    // Datum bez vremenske zone (npr. "2027-01-10") se cita kao UTC.
    public static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();

    public static DateTime? AsUtc(DateTime? value) => value is { } v ? AsUtc(v) : null;
}
