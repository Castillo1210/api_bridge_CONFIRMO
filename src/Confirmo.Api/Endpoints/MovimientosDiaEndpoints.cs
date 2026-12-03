using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Confirmo.Api.Data;
using Confirmo.Api.Models.DTOs;
using Confirmo.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Confirmo.Api.Endpoints;

public static class MovimientosDiaEndpoints
{
    private static readonly Regex CuentaBcp = new(@"^\d{3}-\d{7}-\d-\d{2}$", RegexOptions.Compiled);
    private const int MaxMovimientos = 3000;

    public static void MapMovimientosDiaEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/movimientos-dia")
            .RequireAuthorization()
            .WithTags("MovimientosDia");

        // POST: cargar el Excel "ultimos movimientos" (ya leído) de UNA cuenta BCP.
        group.MapPost("/cargas", async (
            CargaMovimientosDiaRequest request, 
            HttpContext http,
            AppDbContext context,
            ILogger<Program> logger) =>
        {
            var rol = http.User.FindFirst(ClaimTypes.Role)?.Value;
            if (rol is not ("finanzas" or "admin")) return Results.Forbid();

            if (!Guid.TryParse(http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
                return Results.Unauthorized();

            // Validación de cabecera
            var cuenta = (request.Cuenta ?? "").Trim();
            if (!CuentaBcp.IsMatch(cuenta))
                return Results.BadRequest(new { error = $"Cuenta BCP inválido: '{cuenta}'." });

            var moneda = NormalizarMoneda(request.Moneda);
            if (moneda == null)
                return Results.BadRequest(new { error = $"Moneda no reconocida: '{request.Moneda}'." });

            var filas = request.Movimientos ?? new();
            if (filas.Count > MaxMovimientos)
                return Results.BadRequest(new { error = $"Máximo {MaxMovimientos} movimientos por carga." });

            // Normalizar filas + n° de aparición + huella
            var cuentaDigitos = Regex.Replace(cuenta, @"\D", "");
            var conteo = new Dictionary<string, int>();
            var nuevosCandidatos = new List<MovimientoDia>();
            var errores = new List<string>();

            for (var i = 0; i < filas.Count; i++)
            {
                var f = filas[i];
                if (!TryParseFecha(f.Fecha, out var fecha))
                {
                    errores.Add($"Fila { i + 1}: fecha inválida '{f.Fecha}'.");
                    continue;
                }
                DateOnly? fechaValuta = TryParseFecha(f.FechaValuta, out var fv) ? fv : null;

                var descripcion = NormalizarTexto(f.Descripcion, 200);
                var sucursal = NormalizarTexto(f.SucursalAgencia, 30);
                var nroOper = NormalizarTexto(f.NumeroOperacion, 30);
                var usuario = NormalizarTexto(f.Usuario, 30);
                var monto = Math.Round(f.Monto, 2);

                var baseKey = string.Join("|", cuentaDigitos, fecha.ToString("yyyy-MM-dd"), nroOper,
                    monto.ToString("0.00", CultureInfo.InvariantCulture), descripcion, sucursal, usuario);
                var aparicion = conteo.TryGetValue(baseKey, out var n) ? n + 1 : 1;
                conteo[baseKey] = aparicion;

                nuevosCandidatos.Add(new MovimientoDia
                {
                    Huella = Sha256($"{baseKey}|{aparicion}"),
                    Cuenta = cuenta,
                    Moneda = moneda,
                    Fecha = fecha,
                    FechaValuta = fechaValuta,
                    Descripcion = descripcion,
                    Monto = monto,
                    SucursalAgencia = string.IsNullOrEmpty(sucursal) ? null : sucursal,
                    NumeroOperacion = string.IsNullOrEmpty(nroOper) ? null : nroOper,
                    Usuario = string.IsNullOrEmpty(usuario) ? null : usuario,
                    Aparicion = aparicion
                });
            }

            if (errores.Count > 0)
                return Results.BadRequest(new { error = "Hay filas con datos inválidos.", detalle = errores.Take(20) });

            // Cuenta en el maestro (para empresa y después el anexo)
            var cuentasMaestro = await context.CuentasBancarias.AsNoTracking()
                .Select(c => new { c.Id, c.NumeroCuenta, c.EmpresaId })
                .ToListAsync();
            var cuentaMaestro = cuentasMaestro.FirstOrDefault(c =>
                Regex.Replace(c.NumeroCuenta ?? "", @"\D", "") == cuentaDigitos);

            var contenidoHash = Sha256(cuentaDigitos + "#" +
                string.Join(",", nuevosCandidatos.Select(m => m.Huella).OrderBy(h => h, StringComparer.Ordinal)));

            var ahora = DateTimeOffset.UtcNow;

            await using var tx = await context.Database.BeginTransactionAsync();
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({cuentaDigitos}))");

            var carga = new CargaMovimientosDia
            {
                Cuenta = cuenta,
                CuentaBancariaId = cuentaMaestro?.Id,
                EmpresaId = cuentaMaestro?.EmpresaId,
                Moneda = moneda,
                ArchivoNombre =NormalizarTexto(request.ArchivoNombre, 200),
                ContenidoHash = contenidoHash,
                SaldoLiquido = request.SaldoLiquido,
                SaldoContable = request.SaldoContable,
                FilasLeidas = nuevosCandidatos.Count,
                Origen = "appextension",
                UsuarioId = userId,
                CreatedAt = ahora
            };
            context.CargasMovimientosDia.Add(carga);
            await context.SaveChangesAsync();

            var huellas = nuevosCandidatos.Select(m => m.Huella).ToList();
            var existentes = (await context.MovimientosDia.AsNoTracking()
                .Where(m => huellas.Contains(m.Huella))
                .Select(m => m.Huella)
                .ToListAsync()).ToHashSet();

            var nuevos = nuevosCandidatos.Where(m => !existentes.Contains(m.Huella)).ToList();
            foreach (var m in nuevos)
            {
                m.CuentaBancariaId = cuentaMaestro?.Id;
                m.EmpresaId = cuentaMaestro?.EmpresaId;
                m.PrimeraCargaId = carga.Id;
                m.UltimaCargaId = carga.Id;
                m.PrimeraVezEn = ahora;
                m.UltimaVezEn = ahora;
            }
            context.MovimientosDia.AddRange(nuevos);

            carga.FilasNuevas = nuevos.Count;
            carga.FilasRepetidas = nuevosCandidatos.Count - nuevos.Count;
            await context.SaveChangesAsync();

            // Los que ya existían: marcar que esta carga también los trajo
            if (existentes.Count > 0)
            {
                var existentesList = existentes.ToList();
                await context.MovimientosDia
                    .Where(m => existentesList.Contains(m.Huella))
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(m => m.UltimaCargaId, carga.Id)
                        .SetProperty(m => m.UltimaVezEn, ahora));
            }

            await tx.CommitAsync();

            logger.LogInformation("Cortado del día {Cuenta}: {Nuevos} nuevos, {Repetidos} repetidos (carga {CargaId})",
                cuenta, carga.FilasNuevas, carga.FilasRepetidas, carga.Id);

            return Results.Ok(new CargaMovimientosDiaResponse(
                carga.Id, cuenta, moneda, cuentaMaestro != null,
                carga.FilasLeidas, carga.FilasNuevas, carga.FilasRepetidas));
        });
    }

    // Helpers

    private static string? NormalizarMoneda(string? valor)
    {
        var v = (valor ?? "").Trim().ToUpperInvariant();
        if (v is "USD" || v.StartsWith("DÖLAR") || v.StartsWith("DOLAR")) return "USD";
        if (v is "PEN" || v.StartsWith("SOL")) return "PEN";
        return null;
    }

    private static bool TryParseFecha(string? valor, out DateOnly fecha)
    {
        var v = (valor ?? "").Trim();
        return DateOnly.TryParseExact(v, new[] {"dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" } ,
            CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);
    }

    // Recorta, colapsa espacios y pasa a mayúsculas: dos descargas del mismo 
    // movimiento deben dar exactamente el mismo texto (y la misma huella)
    private static string NormalizarTexto(string? valor, int max)
    {
        var v = Regex.Replace((valor ?? "").Trim(), @"\s+", " ").ToUpperInvariant();
        return v.Length > max ? v[..max] : v;
    }

    private static string Sha256(string texto) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto))).ToLowerInvariant();
}