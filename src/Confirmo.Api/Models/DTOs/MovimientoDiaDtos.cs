namespace Confirmo.Api.Models.DTOs;

public record MovimientoDiaInput(
    string Fecha,
    string? FechaValuta,
    string Descripcion,
    decimal Monto,
    string? SucursalAgencia,
    string? NumeroOperacion,
    string? Usuario
);

public record CargaMovimientosDiaRequest(
    string Cuenta,
    string? Titular,
    string Moneda,
    decimal? SaldoLiquido,
    decimal? SaldoContable,
    string? ArchivoNombre,
    List<MovimientoDiaInput> Movimientos
);

public record CargaMovimientosDiaResponse(
    long CargaId,
    string Cuenta,
    string Moneda,
    bool CuentaReconocida,
    int Leidos,
    int Nuevos,
    int Repetidos
);

public record MovimientoDiaResponse(
    long Id, string Cuenta, string Moneda, DateOnly Fecha, string Descripcion, decimal Monto,
    string? SucursalAgencia, string? NumeroOperacion, string? Usuario,
    DateTimeOffset PrimeraVezEn, bool Consolidado
);