using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace SchoolManager.Services.Helpers;

/// <summary>
/// Fecha escolar. La vigencia de un traslado usa el día en la zona del colegio,
/// la misma que muestra el calendario, y no el día UTC.
/// El reloj simulado solo arranca con el entorno IsolatedClock y queda apagado
/// cuando KRONOSCHOOL_QA=1. No hay parámetro, cabecera ni control público.
/// </summary>
public static class SchoolClock
{
    public const string IsolatedEnvironment = "IsolatedClock";

    public static TimeProvider Resolve(string environmentName, IConfiguration configuration)
    {
        var qaHost = string.Equals(Environment.GetEnvironmentVariable("KRONOSCHOOL_QA"), "1", StringComparison.Ordinal);
        if (qaHost || !string.Equals(environmentName, IsolatedEnvironment, StringComparison.Ordinal))
            return TimeProvider.System;

        var raw = configuration["SchoolClock:Utc"];
        if (!DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var instant))
            throw new InvalidOperationException(
                "La instancia IsolatedClock requiere SchoolClock:Utc en la configuración del proceso.");

        return new FixedTimeProvider(instant);
    }

    public static DateOnly LocalToday(TimeProvider clock, TimeZoneInfo zone)
    {
        var utc = DateTime.SpecifyKind(clock.GetUtcNow().UtcDateTime, DateTimeKind.Utc);
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        return DateOnly.FromDateTime(local);
    }
}

public sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _utcNow;

    public FixedTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

    public override DateTimeOffset GetUtcNow() => _utcNow;
}
