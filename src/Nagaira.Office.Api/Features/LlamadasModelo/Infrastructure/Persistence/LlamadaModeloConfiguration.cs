using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;

namespace Nagaira.Office.Features.LlamadasModelo.Infrastructure.Persistence;

public sealed class LlamadaModeloConfiguration : IEntityTypeConfiguration<LlamadaModelo>
{
    public void Configure(EntityTypeBuilder<LlamadaModelo> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<LlamadaModelo> builder)
    {
        builder.ToTable("LlamadasModelo");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.OficinaId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.EjecucionId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.ModeloId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.ProveedorId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.ProveedorCredencialId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.PoliticaEnrutamientoId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.MotivoSeleccion).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.NumeroIntento).HasColumnType("integer").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Estado).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.ErrorCodigo).HasColumnType("text").IsConcurrencyToken();
        builder.Property(entidad => entidad.TokensEntrada).HasColumnType("bigint").IsConcurrencyToken();
        builder.Property(entidad => entidad.TokensSalida).HasColumnType("bigint").IsConcurrencyToken();
        builder.Property(entidad => entidad.CostoEntradaAplicado).HasColumnType("numeric").IsConcurrencyToken();
        builder.Property(entidad => entidad.CostoSalidaAplicado).HasColumnType("numeric").IsConcurrencyToken();
        builder.Property(entidad => entidad.Moneda).HasColumnType("text").IsConcurrencyToken();
        builder.Property(entidad => entidad.CostoTotal).HasColumnType("numeric").IsConcurrencyToken();
        builder.Property(entidad => entidad.FechaHoraInicio).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaHoraFin).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<LlamadaModelo> builder)
    {
        builder.HasOne<Oficina>().WithMany()
            .HasForeignKey(entidad => entidad.OficinaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ejecucion>().WithMany()
            .HasForeignKey(entidad => entidad.EjecucionId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Modelo>().WithMany()
            .HasForeignKey(entidad => entidad.ModeloId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Proveedor>().WithMany()
            .HasForeignKey(entidad => entidad.ProveedorId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProveedorCredencial>().WithMany()
            .HasForeignKey(entidad => entidad.ProveedorCredencialId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PoliticaEnrutamiento>().WithMany()
            .HasForeignKey(entidad => entidad.PoliticaEnrutamientoId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ejecucion>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.EjecucionId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProveedorCredencial>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.ProveedorCredencialId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Modelo>().WithMany()
            .HasForeignKey(entidad => new { entidad.ProveedorId, entidad.ModeloId })
            .HasPrincipalKey(principal => new { principal.ProveedorId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProveedorCredencial>().WithMany()
            .HasForeignKey(entidad => new { entidad.ProveedorId, entidad.ProveedorCredencialId })
            .HasPrincipalKey(principal => new { principal.ProveedorId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
