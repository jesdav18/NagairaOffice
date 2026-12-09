using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;

namespace Nagaira.Office.Features.Conversaciones.Infrastructure.Persistence;

public sealed class ConversacionConfiguration : IEntityTypeConfiguration<Conversacion>
{
    public void Configure(EntityTypeBuilder<Conversacion> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<Conversacion> builder)
    {
        builder.ToTable("Conversaciones");
        builder.Property(entidad => entidad.Version).IsConcurrencyToken();
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.OficinaId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.SolicitudId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.FechaCreacion).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaModificacion).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Property(entidad => entidad.Estado).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<Conversacion> builder)
    {
        builder.HasOne<Oficina>().WithMany()
            .HasForeignKey(entidad => entidad.OficinaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Solicitud>().WithMany()
            .HasForeignKey(entidad => entidad.SolicitudId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Solicitud>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.SolicitudId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
