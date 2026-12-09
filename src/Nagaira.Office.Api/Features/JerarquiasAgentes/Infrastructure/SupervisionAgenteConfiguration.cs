using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.JerarquiasAgentes.Domain;

namespace Nagaira.Office.Features.JerarquiasAgentes.Infrastructure;

public sealed class SupervisionAgenteConfiguration : IEntityTypeConfiguration<SupervisionAgente>
{
    public void Configure(EntityTypeBuilder<SupervisionAgente> builder)
    {
        builder.ToTable("SupervisionesAgentes");
        builder.HasOne<Nagaira.Office.Features.Oficinas.Domain.Entities.Oficina>()
            .WithMany().HasForeignKey(x => x.OficinaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Agentes.Domain.Entities.Agente>()
            .WithMany().HasForeignKey(x => x.AgenteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Agentes.Domain.Entities.Agente>()
            .WithMany().HasForeignKey(x => x.SupervisorId).OnDelete(DeleteBehavior.Restrict);

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.OficinaId, x.AgenteId, x.Version }).IsUnique();
        builder.HasIndex(x => new { x.OficinaId, x.AgenteId }).IsUnique()
            .HasFilter("\"VigenteHasta\" IS NULL");
        builder.Property(x => x.VigenteHasta).IsConcurrencyToken();
    }
}
