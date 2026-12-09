using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.AgentRuntime.Domain;

namespace Nagaira.Office.Features.AgentRuntime.Infrastructure;

public sealed class SesionAgenteConfiguration : IEntityTypeConfiguration<SesionAgente>
{
    public void Configure(EntityTypeBuilder<SesionAgente> builder)
    {
        builder.ToTable("SesionesAgentes");
        builder.HasOne<Nagaira.Office.Features.Oficinas.Domain.Entities.Oficina>()
            .WithMany().HasForeignKey(x => x.OficinaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Modelos.Domain.Entities.Modelo>()
            .WithMany().HasForeignKey(x => x.ModeloId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Proveedores.Domain.Entities.Proveedor>()
            .WithMany().HasForeignKey(x => x.ProveedorId).OnDelete(DeleteBehavior.Restrict);

        builder.HasKey(x => x.Id);
        builder.HasOne<Nagaira.Office.Features.Conversaciones.Domain.Entities.Conversacion>()
            .WithMany().HasForeignKey(x => x.ConversacionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Agentes.Domain.Entities.Agente>()
            .WithMany().HasForeignKey(x => x.AgenteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Tareas.Domain.Entities.Tarea>()
            .WithMany().HasForeignKey(x => x.TareaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Mensajes.Domain.Entities.Mensaje>()
            .WithMany().HasForeignKey(x => x.MensajeCheckpointId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.Property(x => x.HuellaConfiguracion).HasMaxLength(64);
        builder.HasIndex(x => new { x.ConversacionId, x.AgenteId, x.Alcance })
            .IsUnique().HasFilter("\"Estado\" = 'ACTIVA'");
    }
}
