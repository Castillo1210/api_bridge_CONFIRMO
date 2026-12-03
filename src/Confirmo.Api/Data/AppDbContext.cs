using Confirmo.Api.Data.Configurations;
using Confirmo.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Confirmo.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) {}

    public DbSet<Deposito> Depositos => Set<Deposito>();
    public DbSet<Banco> Bancos => Set<Banco>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Sucursal> Sucursales => Set<Sucursal>();
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<CuentaBancaria> CuentasBancarias => Set<CuentaBancaria>();
    public DbSet<Trabajador> Trabajadores => Set<Trabajador>();
    public DbSet<DepositMessage> DepositMessages => Set<DepositMessage>();
    public DbSet<VoucherBusinessError> VoucherBusinessErrors => Set<VoucherBusinessError>();
    public DbSet<VendedorMessage> VendedorMessages => Set<VendedorMessage>();
    public DbSet<PlantillaMensajeSistema> PlantillasMensajesSistema => Set<PlantillaMensajeSistema>();
    public DbSet<DepositoRegularizacion> DepositoRegularizaciones => Set<DepositoRegularizacion>();
    public DbSet<Aviso> Avisos => Set<Aviso>();
    public DbSet<EnvioAvisoLog> EnvioAvisoLogs => Set<EnvioAvisoLog>();
    public DbSet<AvisoImagenGaleria> AvisosImagenesGaleria => Set<AvisoImagenGaleria>();
    public DbSet<ZavuPlantilla> ZavuPlantillas => Set<ZavuPlantilla>();
    public DbSet<DepositoRechazoHistorial> DepositoRechazosHistorial => Set<DepositoRechazoHistorial>();
    public DbSet<DepositoCorreccion> DepositoCorrecciones => Set<DepositoCorreccion>();
    public DbSet<DepositoEvento> DepositoEventos => Set<DepositoEvento>();
    public DbSet<MotivoRechazo> MotivosRechazo => Set<MotivoRechazo>();
    public DbSet<CargaMovimientosDia> CargasMovimientosDia => Set<CargaMovimientosDia>();
    public DbSet<MovimientoDia> MovimientosDia => Set<MovimientoDia>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}