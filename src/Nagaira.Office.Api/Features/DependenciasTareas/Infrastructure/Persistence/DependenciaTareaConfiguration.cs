using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;

namespace Nagaira.Office.Features.DependenciasTareas.Infrastructure.Persistence;

public sealed class DependenciaTareaConfiguration : IEntityTypeConfiguration<DependenciaTarea>
{
    public void Configure(EntityTypeBuilder<DependenciaTarea> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<DependenciaTarea> builder)
    {
        builder.ToTable("DependenciasTareas");
        builder.HasKey(entidad => new { entidad.TareaId, entidad.TareaPredecesoraId });
        builder.Property(entidad => entidad.OficinaId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.TareaId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.TareaPredecesoraId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.TipoDependencia).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.SolicitudId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<DependenciaTarea> builder)
    {
        builder.HasOne<Oficina>().WithMany()
            .HasForeignKey(entidad => entidad.OficinaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => entidad.TareaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => entidad.TareaPredecesoraId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Solicitud>().WithMany()
            .HasForeignKey(entidad => entidad.SolicitudId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.TareaId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.TareaPredecesoraId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Solicitud>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.SolicitudId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.SolicitudId, entidad.TareaId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.SolicitudId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.SolicitudId, entidad.TareaPredecesoraId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.SolicitudId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
