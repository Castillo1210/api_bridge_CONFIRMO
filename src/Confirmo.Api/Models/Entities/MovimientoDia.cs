namespace Confirmo.Api.Models.Entities;

public class CargaMovimientosDia
{
    public long Id { get; set; }
    public string Cuenta { get; set; } = string.Empty;
    public Guid? CuentaBancariaId { get; set; }
    public Guid? EmpresaId { get; set; }
    public string Moneda { get; set; } = string.Empty;
    public string? ArchivoNombre { get; set; }
    public string ContenidoHash { get; set; } = string.Empty;
    public decimal? SaldoLiquido { get; set; }
    public decimal? SaldoContable { get; set; }
    public int FilasLeidas { get; set; }
    public int FilasNuevas { get; set; }
    public int FilasRepetidas { get; set; }
    public string Origen { get; set; } = "appextension";
    public Guid? UsuarioId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class MovimientoDia
{
    public long Id { get; set; }
    public string Huella { get; set; } = string.Empty;
    public string Cuenta { get; set; } = string.Empty;
    public Guid? CuentaBancariaId { get; set; }
    public Guid? EmpresaId { get; set; }
    public string Moneda { get; set; } = string.Empty;
    public DateOnly Fecha { get; set; }
    public DateOnly? FechaValuta { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public decimal Monto { get; set; }
    public string? SucursalAgencia { get; set; }
    public string? NumeroOperacion { get; set; }
    public string? Usuario { get; set; }
    public int Aparicion { get; set; }
    public long PrimeraCargaId { get; set; }
    public long UltimaCargaId { get; set; }
    public DateTimeOffset PrimeraVezEn { get; set; }
    public DateTimeOffset UltimaVezEn { get; set; }

    public long? MovimientoBancarioId { get; set; }
    public DateTimeOffset? ConsolidadoEn { get; set; }

    public CargaMovimientosDia? PrimeraCarga { get; set; }
}