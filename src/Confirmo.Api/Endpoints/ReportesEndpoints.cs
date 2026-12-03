using System.Security.Claims;
using Confirmo.Api.Data;
using Confirmo.Api.Models.DTOs;
using Confirmo.Api.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Confirmo.Api.Endpoints;

public static class ReportesEndpoints
{
    private static readonly TimeSpan PeruOffset = TimeSpan.FromHours(-5);

    public static void MapReportesEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/reportes")
            .RequireAuthorization()
            .WithTags("Reportes");

        // GET: tarjetas resumen
        group.MapGet("/summary", async ([FromQuery] string? period, HttpContext http, AppDbContext context) =>
        {
            var userId = GetUserId(http);
            var user = await context.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == userId);
            if (user == null || (user.Rol != "finanzas" && user.Rol != "admin"))
                return Results.Forbid();

            var (desde, hasta) = ResolverPeriodRange(period);

            var depositosPeriodo = await context.Depositos
                .AsNoTracking()
                .Where(d => d.FechaRegistro >= desde && d.FechaRegistro < hasta)
                .Select(d => new { d.Moneda, d.Estado, d.Monto })
                .ToListAsync();

            var summary = depositosPeriodo
                .GroupBy(d => d.Moneda)
                .Select(g => new ReporteMonedaSummary(
                    g.Key,
                    g.Where(d => d.Estado == DepositStates.Confirmado).Sum(d => d.Monto),
                    g.Count(),
                    g.Count(d => d.Estado == DepositStates.Confirmado)
                ))
                .ToList();

            return Results.Ok(new ReporteSummaryResponse(summary));
        });

        // GET: serie diaria de validados vs rechazados
        group.MapGet("/tendencia", async ([FromQuery] string? trendPeriod, HttpContext http, AppDbContext context) =>
        {
            var userId = GetUserId(http);
            var user = await context.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == userId);
            if (user == null || (user.Rol != "finanzas" && user.Rol != "admin"))
                return Results.Forbid();

            var dias = trendPeriod switch
            {
                "semana" => 7,
                "año" => 365,
                _ => 30
            };

            var desdeUtc = DateTimeOffset.UtcNow.AddDays(-dias);

            var depositos = await context.Depositos
                .AsNoTracking()
                .Where(d => d.FechaValidacion != null && d.FechaValidacion >= desdeUtc
                    && (d.Estado == DepositStates.Confirmado || d.Estado == DepositStates.Rechazado))
                .Select(d => new { d.Estado, d.FechaValidacion })
                .ToListAsync();

            var tendencia = depositos
                .GroupBy(d => d.FechaValidacion!.Value.ToOffset(PeruOffset).Date)
                .OrderBy(g => g.Key)
                .Select(g => new ReporteTendenciaDia(
                    g.Key.ToString("dd/MM"),
                    g.Count(d => d.Estado == DepositStates.Confirmado),
                    g.Count(d => d.Estado == DepositStates.Rechazado)
                ))
                .ToList();

            return Results.Ok(new ReporteTendenciaResponse(tendencia));
        });

        group.MapGet("/analistas", async (
            [FromQuery] DateOnly? desde,
            [FromQuery] DateOnly? hasta,
            HttpContext http,
            AppDbContext context
        ) =>
        {
            var userId = GetUserId(http);
            var user = await context.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == userId);
            if (user == null || (user.Rol != "finanzas" && user.Rol != "admin"))
                return Results.Forbid();

            var hoyPeru = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(PeruOffset).DateTime);
            var d1 = desde ?? new DateOnly(hoyPeru.Year, hoyPeru.Month, 1);
            var d2 = hasta ?? hoyPeru;
            if (d2 < d1) return Results.BadRequest(new { error = "'desde' no puede ser posterior a 'hasta'." });
            if (d2.DayNumber - d1.DayNumber > 366) return Results.BadRequest(new { error = "El rango máximo es de un año." });

            // Días calendario de Lima -> instantes UTC
            var inicio = new DateTimeOffset(d1.ToDateTime(TimeOnly.MinValue), PeruOffset).ToUniversalTime();
            var fin = new DateTimeOffset(d2.AddDays(1).ToDateTime(TimeOnly.MinValue), PeruOffset).ToUniversalTime();

            // Por fecha de LLEGADA original (no la que mueve "traer rezagados").
            var resueltos = await context.Depositos.AsNoTracking()
                .Where(d => d.ValidadoPor != null
                            && (d.Estado == DepositStates.Confirmado || d.Estado == DepositStates.Rechazado)
                            && (d.FechaRegistroOriginal ?? d.FechaRegistro) >= inicio
                            && (d.FechaRegistroOriginal ?? d.FechaRegistro) < fin)
                .Select(d => new
                {
                    ValidadoPor = d.ValidadoPor!.Value,
                    d.Estado,
                    d.Monto,
                    d.Moneda,
                    Llegada = d.FechaRegistroOriginal ?? d.FechaRegistro,
                    d.FechaValidacion,
                    Motivo = d.MotivoRechazo ?? d.Observaciones
                }).ToListAsync();

            var ids = resueltos.Select(r => r.ValidadoPor).Distinct().ToList();
            var nombres = await context.Profiles.AsNoTracking()
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.FullName);

            // Un rechazo puede tener varios motivos (chips, uno por línea): cuenta cada uno
            static IEnumerable<string> Lineas(string? texto) => (texto ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);

            static double? Mediana(List<double> v)
            {
                if (v.Count == 0) return null;
                var s = v.OrderBy(x => x).ToList();
                return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
            }

            static List<MotivoConteo> Top(IEnumerable<string> motivos, int n) => motivos
                .GroupBy(m => m)
                .Select(g => new MotivoConteo(g.Key, g.Count()))
                .OrderByDescending(m => m.Veces).ThenBy(m => m.Motivo)
                .Take(n).ToList();

            var analistas = resueltos
                .GroupBy(r => r.ValidadoPor)
                .Select(g =>
                {
                    var confirmados = g.Where(r => r.Estado == DepositStates.Confirmado).ToList();
                    var rechazados = g.Where(r => r.Estado == DepositStates.Rechazado).ToList();
                    // Tiempo hasta confirmar: solo confirmados (al rechazar no se guarda la hora exacta)
                    var tiempos = confirmados
                        .Where(r => r.FechaValidacion.HasValue && r.FechaValidacion.Value >= r.Llegada)
                        .Select(r => (r.FechaValidacion!.Value - r.Llegada).TotalMinutes)
                        .ToList();

                    return new ReporteAnalistaFila(
                        g.Key,
                        nombres.TryGetValue(g.Key, out var n) ? n : "Sin nombre",
                        confirmados.Count,
                        rechazados.Count,
                        confirmados.Where(r => r.Moneda != "USD").Sum(r => r.Monto),
                        confirmados.Where(r => r.Moneda == "USD").Sum(r => r.Monto),
                        tiempos.Count > 0 ? tiempos.Average() : null,
                        Mediana(tiempos),
                        Top(rechazados.SelectMany(r => Lineas(r.Motivo)), 3)
                    );
                })
                .OrderByDescending(a => a.Confirmados + a.Rechazados)
                .ToList();

            var motivosEquipo = Top(resueltos
                .Where(r => r.Estado == DepositStates.Rechazado)
                .SelectMany(r => Lineas(r.Motivo)), 8);

            return Results.Ok(new ReporteAnalistaResponse(d1, d2, analistas, motivosEquipo));
        });
    }

    private static (DateTimeOffset desde, DateTimeOffset hasta) ResolverPeriodRange(string? period)
    {
        var hoyPeru = DateTimeOffset.UtcNow.ToOffset(PeruOffset).Date;

        DateTime desdeFecha = period switch
        {
            "hoy" => hoyPeru,
            "semana" => hoyPeru.AddDays(-(((int)hoyPeru.DayOfWeek + 6) % 7)),
            _ => new DateTime(hoyPeru.Year, hoyPeru.Month, 1)
        };

        var desde = new DateTimeOffset(desdeFecha, PeruOffset).ToUniversalTime();
        var hasta = DateTimeOffset.UtcNow;

        return (desde, hasta);
    }

    private static Guid GetUserId(HttpContext http) => Guid.Parse(http.User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
}