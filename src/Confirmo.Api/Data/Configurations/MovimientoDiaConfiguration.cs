using Confirmo.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Confirmo.Api.Data.Configurations;

public class CargaMovimientosDiaConfiguration : IEntityTypeConfiguration<CargaMovimientosDia>
{
    public void Configure(EntityTypeBuilder<CargaMovimientosDia> builder)
    {
        builder.ToTable("cargas_movimientos_dia", "public");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).UseIdentityAlwaysColumn();
        builder.Property(c => c.Cuenta).HasMaxLength(30).IsRequired();
        builder.Property(c => c.Moneda).HasMaxLength(3).IsRequired();
        builder.Property(c => c.ArchivoNombre).HasMaxLength(200);
        builder.Property(c => c.ContenidoHash).HasMaxLength(64).IsRequired();
        builder.Property(c => c.SaldoLiquido).HasPrecision(18, 2);
        builder.Property(c => c.SaldoContable).HasPrecision(18, 2);
        builder.Property(c => c.Origen).HasMaxLength(30).IsRequired();
        builder.Property(c => c.CreatedAt).HasDefaultValueSql("now()");
        builder.HasIndex(c => new { c.Cuenta, c.CreatedAt });
    }
}

public class MovimientoDiaConfiguration : IEntityTypeConfiguration<MovimientoDia>
{
    public void Configure(EntityTypeBuilder<MovimientoDia> builder)
    {
        builder.ToTable("movimientos_dia", "public");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Huella).HasMaxLength(64).IsRequired();
        builder.Property(m => m.Cuenta).HasMaxLength(30).IsRequired();
        builder.Property(m => m.Moneda).HasMaxLength(3).IsRequired();
        builder.Property(m => m.Descripcion).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Monto).HasPrecision(18, 2);
        builder.Property(m => m.SucursalAgencia).HasMaxLength(30);
        builder.Property(m => m.NumeroOperacion).HasMaxLength(30);
        builder.Property(m => m.Usuario).HasMaxLength(30);

        builder.HasIndex(m => m.Huella).IsUnique();
        builder.HasIndex(m => new { m.Cuenta, m.Fecha });
        builder.HasIndex(m => new { m.Fecha, m.Monto });
        builder.HasIndex(m => m.NumeroOperacion);
        builder.HasIndex(m => m.ConsolidadoEn);

        builder.HasOne(m => m.PrimeraCarga).WithMany()
            .HasForeignKey(m => m.PrimeraCargaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}