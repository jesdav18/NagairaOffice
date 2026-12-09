using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.JerarquiasAgentes.Domain;

namespace Nagaira.Office.Features.JerarquiasAgentes.Infrastructure;

public sealed class SupervisionAgenteConfiguration : IEntityTypeConfiguration<SupervisionAgente>
{
    public void Configure(EntityTypeBuilder<SupervisionAgente> builder)
    {
        builder.ToTable("SupervisionesAgentes");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.OficinaId, x.AgenteId, x.Version }).IsUnique();
        builder.HasIndex(x => new { x.OficinaId, x.AgenteId }).IsUnique()
            .HasFilter("\"VigenteHasta\" IS NULL");
        builder.Property(x => x.VigenteHasta).IsConcurrencyToken();
    }
}
