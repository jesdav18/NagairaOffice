using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.Memorias.Domain.Entities;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.CapacidadesConfiguracion.Infrastructure;

public sealed class ConexionHerramientaRelacionesConfiguration : IEntityTypeConfiguration<ConexionHerramienta>
{
    public void Configure(EntityTypeBuilder<ConexionHerramienta> b)
    {
        b.HasOne<ProveedorCredencial>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.CredencialId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EntornoEjecucionRelacionesConfiguration : IEntityTypeConfiguration<EntornoEjecucion>
{
    public void Configure(EntityTypeBuilder<EntornoEjecucion> b)
    {
        b.HasOne<ProveedorCredencial>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.CredencialId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecursoTrabajoRelacionesConfiguration : IEntityTypeConfiguration<RecursoTrabajo>
{
    public void Configure(EntityTypeBuilder<RecursoTrabajo> b)
    {
        b.HasOne<ProveedorCredencial>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.CredencialId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<EntornoEjecucion>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.EntornoEjecucionId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Agente>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.AgentePropietarioId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class HerramientaRelacionesConfiguration : IEntityTypeConfiguration<Herramienta>
{
    public void Configure(EntityTypeBuilder<Herramienta> b)
    {
        b.HasOne<ConexionHerramienta>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.ConexionId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AccionHerramientaRelacionesConfiguration : IEntityTypeConfiguration<AccionHerramienta>
{
    public void Configure(EntityTypeBuilder<AccionHerramienta> b)
    {
        b.HasAlternateKey(x => new { x.OficinaId, x.HerramientaId, x.PermisoRequeridoId, x.Id });
        b.HasOne<Herramienta>().WithMany()
            .HasForeignKey(x => x.HerramientaId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Permiso>().WithMany()
            .HasForeignKey(x => x.PermisoRequeridoId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AgentePermisoRelacionesConfiguration : IEntityTypeConfiguration<AgentePermiso>
{
    public void Configure(EntityTypeBuilder<AgentePermiso> b)
    {
        b.HasOne<AccionHerramienta>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.HerramientaId, x.PermisoId, x.AccionHerramientaId })
            .HasPrincipalKey(x => new { x.OficinaId, x.HerramientaId, x.PermisoRequeridoId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Agente>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.AgenteId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Herramienta>().WithMany()
            .HasForeignKey(x => x.HerramientaId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RecursoTrabajo>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.RecursoId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<EntornoEjecucion>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.EntornoId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvocacionHerramientaRelacionesConfiguration : IEntityTypeConfiguration<InvocacionHerramienta>
{
    public void Configure(EntityTypeBuilder<InvocacionHerramienta> b)
    {
        b.HasOne<Ejecucion>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.EjecucionId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AccionHerramienta>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.AccionHerramientaId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<EntornoEjecucion>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.EntornoId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Artefacto>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.ParametrosArtefactoId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Artefacto>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.ConfiguracionEfectivaArtefactoId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Artefacto>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.ResultadoArtefactoId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Mensaje>().WithMany()
            .HasForeignKey(x => x.MensajeOrigenId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvocacionHerramientaRecursoRelacionesConfiguration : IEntityTypeConfiguration<InvocacionHerramientaRecurso>
{
    public void Configure(EntityTypeBuilder<InvocacionHerramientaRecurso> b)
    {
        b.HasOne<InvocacionHerramienta>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.InvocacionId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RecursoTrabajo>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.RecursoId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AprobacionRelacionesConfiguration : IEntityTypeConfiguration<Aprobacion>
{
    public void Configure(EntityTypeBuilder<Aprobacion> b)
    {
        b.HasOne<InvocacionHerramienta>().WithMany()
            .HasForeignKey(x => x.InvocacionHerramientaId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MensajeRelacionesConfiguration : IEntityTypeConfiguration<Mensaje>
{
    public void Configure(EntityTypeBuilder<Mensaje> b)
    {
        b.HasOne<InvocacionHerramienta>().WithMany()
            .HasForeignKey(x => x.InvocacionHerramientaId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EventoEjecucionRelacionesConfiguration : IEntityTypeConfiguration<EventoEjecucion>
{
    public void Configure(EntityTypeBuilder<EventoEjecucion> b)
    {
        b.Property(x => x.Datos).HasColumnType("jsonb");
        b.HasOne<InvocacionHerramienta>().WithMany()
            .HasForeignKey(x => x.InvocacionHerramientaId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EjecucionRelacionesConfiguration : IEntityTypeConfiguration<Ejecucion>
{
    public void Configure(EntityTypeBuilder<Ejecucion> b)
    {
        b.HasOne<EntornoEjecucion>().WithMany()
            .HasForeignKey(x => new { x.OficinaId, x.EntornoEjecucionId })
            .HasPrincipalKey(x => new { x.OficinaId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MemoriaRelacionesConfiguration : IEntityTypeConfiguration<Memoria>
{
    public void Configure(EntityTypeBuilder<Memoria> b)
    {
        b.Property(x => x.Metadatos).HasColumnType("jsonb");
        b.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => x.UsuarioId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Mensaje>().WithMany()
            .HasForeignKey(x => x.MensajeOrigenId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Artefacto>().WithMany()
            .HasForeignKey(x => x.ArtefactoOrigenId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ArtefactoRelacionesConfiguration : IEntityTypeConfiguration<Artefacto>
{
    public void Configure(EntityTypeBuilder<Artefacto> b)
    {
        b.HasAlternateKey(x => new { x.OficinaId, x.Id });
        b.Property(x => x.Metadatos).HasColumnType("jsonb");
    }
}

public sealed class ProveedorCredencialRelacionesConfiguration : IEntityTypeConfiguration<ProveedorCredencial>
{
    public void Configure(EntityTypeBuilder<ProveedorCredencial> b)
    {
        b.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => x.UsuarioPropietarioId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

