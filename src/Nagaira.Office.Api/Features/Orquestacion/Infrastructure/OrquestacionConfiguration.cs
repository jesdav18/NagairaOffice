using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Orquestacion.Domain;
namespace Nagaira.Office.Features.Orquestacion.Infrastructure;
public sealed class PoliticaOrquestacionConfiguration : IEntityTypeConfiguration<PoliticaOrquestacion>
{
    public void Configure(EntityTypeBuilder<PoliticaOrquestacion> b) { b.ToTable("PoliticasOrquestacion"); b.HasKey(x => x.Id); b.HasIndex(x => new { x.Codigo, x.Version }).IsUnique(); }
}
public sealed class SolicitudAgenteConfiguration : IEntityTypeConfiguration<SolicitudAgente>
{
    public void Configure(EntityTypeBuilder<SolicitudAgente> b) { b.ToTable("SolicitudesAgentes"); b.HasKey(x => new { x.SolicitudId, x.AgenteId }); }
}
