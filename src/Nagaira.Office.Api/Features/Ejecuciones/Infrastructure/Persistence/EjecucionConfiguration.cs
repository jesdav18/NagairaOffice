using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;

namespace Nagaira.Office.Features.Ejecuciones.Infrastructure.Persistence;

public sealed class EjecucionConfiguration : IEntityTypeConfiguration<Ejecucion>
{
    public void Configure(EntityTypeBuilder<Ejecucion> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<Ejecucion> builder)
    {
        builder.ToTable("Ejecuciones");
        builder.Property(entidad => entidad.TokenArrendamiento).IsConcurrencyToken();
        builder.Property(entidad => entidad.ArrendamientoHasta).IsConcurrencyToken();
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.OficinaId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.AgenteId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.TareaId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.Estado).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaHoraInicio).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.CheckpointReferencia).HasColumnType("text").IsConcurrencyToken();
        builder.Property(entidad => entidad.FechaHoraReanudacion).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Property(entidad => entidad.FechaHoraFin).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<Ejecucion> builder)
    {
        builder.HasOne<Nagaira.Office.Features.AgentRuntime.Domain.SesionAgente>().WithMany()
            .HasForeignKey(x => x.SesionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Oficina>().WithMany()
            .HasForeignKey(entidad => entidad.OficinaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => entidad.AgenteId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => entidad.TareaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.AgenteId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.TareaId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
