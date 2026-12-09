using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Presupuestos.Domain;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Features.Presupuestos.Infrastructure;

public sealed class PoliticaPresupuestoConfiguration : IEntityTypeConfiguration<PoliticaPresupuesto>
{
    public void Configure(EntityTypeBuilder<PoliticaPresupuesto> builder)
    {
        builder.ToTable("PoliticasPresupuesto");
        builder.HasOne<Nagaira.Office.Features.Oficinas.Domain.Entities.Oficina>()
            .WithMany().HasForeignKey(x => x.OficinaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Agentes.Domain.Entities.Agente>()
            .WithMany().HasForeignKey(x => x.AgenteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Nagaira.Office.Features.Solicitudes.Domain.Entities.Solicitud>()
            .WithMany().HasForeignKey(x => x.SolicitudId).OnDelete(DeleteBehavior.Restrict);

        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.OficinaId, x.ClavePolitica, x.Revision }).IsUnique();
        builder.HasIndex(x => new { x.OficinaId, x.ClavePolitica }).IsUnique()
            .HasFilter("\"Vigente\"");
        builder.Property(x => x.Vigente).IsConcurrencyToken();
        builder.Property(x => x.Limite).HasPrecision(28, 12);
    }
}

public sealed class AdmisionPresupuestoConfiguration : IEntityTypeConfiguration<AdmisionPresupuesto>
{
    public void Configure(EntityTypeBuilder<AdmisionPresupuesto> builder)
    {
        builder.ToTable("AdmisionesPresupuesto");
        builder.HasKey(x => new { x.PoliticaId, x.OperacionId });
        builder.HasOne<PoliticaPresupuesto>().WithMany().HasForeignKey(x => x.PoliticaId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LlamadaModelo>().WithMany().HasForeignKey(x => x.LlamadaModeloId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InvocacionHerramienta>().WithMany().HasForeignKey(x => x.InvocacionHerramientaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
