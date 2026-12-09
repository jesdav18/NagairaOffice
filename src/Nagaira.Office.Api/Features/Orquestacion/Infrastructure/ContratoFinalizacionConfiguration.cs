using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Orquestacion.Domain;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed class ContratoFinalizacionConfiguration : IEntityTypeConfiguration<ContratoFinalizacion>
{
    public void Configure(EntityTypeBuilder<ContratoFinalizacion> builder)
    {
        builder.ToTable("ContratosFinalizacion");
        builder.HasOne<Nagaira.Office.Features.Oficinas.Domain.Entities.Oficina>()
            .WithMany().HasForeignKey(x => x.OficinaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Solicitudes.Domain.Entities.Solicitud>()
            .WithMany().HasForeignKey(x => x.SolicitudId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Tareas.Domain.Entities.Tarea>()
            .WithMany().HasForeignKey(x => x.TareaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Orquestacion.Domain.PoliticaOrquestacion>()
            .WithMany().HasForeignKey(x => x.PoliticaOrquestacionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Orquestacion.Domain.ContratoFinalizacion>()
            .WithMany().HasForeignKey(x => x.ContratoAnteriorId).OnDelete(DeleteBehavior.Restrict);

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Fuentes).HasColumnType("jsonb");
        builder.Property(x => x.Huella).HasMaxLength(64);
        builder.HasIndex(x => new { x.SolicitudId, x.TareaId, x.Revision }).IsUnique()
            .HasFilter("\"TareaId\" IS NOT NULL");
        builder.HasIndex(x => new { x.SolicitudId, x.Revision }).IsUnique()
            .HasFilter("\"TareaId\" IS NULL");
    }
}
