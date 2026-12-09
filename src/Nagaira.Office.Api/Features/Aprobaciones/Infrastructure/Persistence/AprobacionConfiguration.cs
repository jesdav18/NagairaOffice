using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;

namespace Nagaira.Office.Features.Aprobaciones.Infrastructure.Persistence;

public sealed class AprobacionConfiguration : IEntityTypeConfiguration<Aprobacion>
{
    public void Configure(EntityTypeBuilder<Aprobacion> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<Aprobacion> builder)
    {
        builder.ToTable("Aprobaciones");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.OficinaId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.TareaId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.EjecucionId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.AgenteSolicitanteId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.AgenteAprobadorId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.Accion).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Motivo).HasColumnType("text").IsConcurrencyToken();
        builder.Property(entidad => entidad.Estado).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaSolicitud).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaDecision).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<Aprobacion> builder)
    {
        builder.HasOne<Nagaira.Office.Features.Orquestacion.Domain.ContratoFinalizacion>()
            .WithMany().HasForeignKey(x => x.ContratoFinalizacionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Oficina>().WithMany()
            .HasForeignKey(entidad => entidad.OficinaId)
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
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => entidad.AgenteSolicitanteId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => entidad.AgenteAprobadorId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tarea>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.TareaId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ejecucion>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.EjecucionId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.AgenteSolicitanteId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.AgenteAprobadorId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
