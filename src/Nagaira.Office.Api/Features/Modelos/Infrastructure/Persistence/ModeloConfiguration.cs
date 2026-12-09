using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Modelos.Domain.Entities;

namespace Nagaira.Office.Features.Modelos.Infrastructure.Persistence;

public sealed class ModeloConfiguration : IEntityTypeConfiguration<Modelo>
{
    public void Configure(EntityTypeBuilder<Modelo> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<Modelo> builder)
    {
        builder.ToTable("Modelos");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.ProveedorId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Nombre).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Descripcion).HasColumnType("text").IsConcurrencyToken();
        builder.Property(entidad => entidad.Identificador).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.CostoEntrada).HasColumnType("numeric").IsConcurrencyToken();
        builder.Property(entidad => entidad.CostoSalida).HasColumnType("numeric").IsConcurrencyToken();
        builder.Property(entidad => entidad.VentanaContexto).HasColumnType("bigint").IsConcurrencyToken();
        builder.Property(entidad => entidad.MaxTokensSalida).HasColumnType("integer").IsConcurrencyToken();
        builder.Property(entidad => entidad.CalidadEstimada).HasColumnType("numeric").IsConcurrencyToken();
        builder.Property(entidad => entidad.FechaUltimaSincronizacion).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Property(entidad => entidad.OrigenDatos).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Moneda).HasColumnType("text").IsConcurrencyToken();
        builder.Property(entidad => entidad.UnidadPrecioTokens).HasColumnType("bigint").IsConcurrencyToken();
        builder.Property(entidad => entidad.ConfiguracionRuntime).HasColumnType("jsonb").IsConcurrencyToken();
        builder.HasIndex(entidad => new { entidad.ProveedorId, entidad.Identificador }).IsUnique();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<Modelo> builder)
    {
        builder.HasOne<Proveedor>().WithMany()
            .HasForeignKey(entidad => entidad.ProveedorId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
