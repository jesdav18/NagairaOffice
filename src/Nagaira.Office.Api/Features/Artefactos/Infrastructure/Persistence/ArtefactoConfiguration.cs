using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Artefactos.Domain.Entities;

namespace Nagaira.Office.Features.Artefactos.Infrastructure.Persistence;

public sealed class ArtefactoConfiguration : IEntityTypeConfiguration<Artefacto>
{
    public void Configure(EntityTypeBuilder<Artefacto> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<Artefacto> builder)
    {
        builder.ToTable("Artefactos");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.OficinaId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.SolicitudId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.TareaId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.EjecucionId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.Nombre).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Tipo).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Ubicacion).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaCreacion).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<Artefacto> builder)
    {
        builder.HasOne<Nagaira.Office.Features.Orquestacion.Domain.ContratoFinalizacion>()
            .WithMany().HasForeignKey(x => x.ContratoFinalizacionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Artefacto>().WithMany().HasForeignKey(x => x.ArtefactoAnteriorId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Oficina>().WithMany()
            .HasForeignKey(entidad => entidad.OficinaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Solicitud>().WithMany()
            .HasForeignKey(entidad => entidad.SolicitudId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => entidad.TareaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ejecucion>().WithMany()
            .HasForeignKey(entidad => entidad.EjecucionId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Solicitud>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.SolicitudId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.TareaId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ejecucion>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.EjecucionId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.SolicitudId, entidad.TareaId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.SolicitudId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
