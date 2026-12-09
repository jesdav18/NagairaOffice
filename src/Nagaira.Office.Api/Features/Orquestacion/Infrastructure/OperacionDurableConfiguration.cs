using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Orquestacion.Domain;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed class ActivacionAgenteConfiguration : IEntityTypeConfiguration<ActivacionAgente>
{
    public void Configure(EntityTypeBuilder<ActivacionAgente> builder)
    {
        builder.ToTable("ActivacionesAgentes");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.ConversacionId, x.ClaveOperacion }).IsUnique();
        builder.HasIndex(x => x.EjecucionId);
        builder.Property(x => x.ClaveOperacion).IsRequired();
    }
}

public sealed class DecisionEstadoConfiguration : IEntityTypeConfiguration<DecisionEstado>
{
    public void Configure(EntityTypeBuilder<DecisionEstado> builder)
    {
        builder.ToTable("DecisionesEstado");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.MensajeRespuestaId).IsUnique();
        builder.HasIndex(x => new { x.EjecucionId, x.Estado });
        builder.Property(x => x.Estado).IsConcurrencyToken();
        builder.Property(x => x.Propuesta).HasColumnType("jsonb");
        builder.Property(x => x.Decision).HasColumnType("jsonb");
    }
}

public sealed class EfectoDecisionConfiguration : IEntityTypeConfiguration<EfectoDecision>
{
    public void Configure(EntityTypeBuilder<EfectoDecision> builder)
    {
        builder.ToTable("EfectosDecision");
        builder.HasOne<DecisionEstado>().WithMany().HasForeignKey(x => x.DecisionEstadoId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DecisionEstadoId, x.ClaveOperacion }).IsUnique();
        builder.Property(x => x.Estado).IsConcurrencyToken();
    }
}
