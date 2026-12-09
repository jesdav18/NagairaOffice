using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Orquestacion.Domain;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed class ContratoFinalizacionConfiguration : IEntityTypeConfiguration<ContratoFinalizacion>
{
    public void Configure(EntityTypeBuilder<ContratoFinalizacion> builder)
    {
        builder.ToTable("ContratosFinalizacion");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Fuentes).HasColumnType("jsonb");
        builder.Property(x => x.Huella).HasMaxLength(64);
        builder.HasIndex(x => new { x.SolicitudId, x.TareaId, x.Revision }).IsUnique()
            .HasFilter("\"TareaId\" IS NOT NULL");
        builder.HasIndex(x => new { x.SolicitudId, x.Revision }).IsUnique()
            .HasFilter("\"TareaId\" IS NULL");
    }
}
