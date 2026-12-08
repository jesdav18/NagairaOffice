using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;

public sealed class InvocacionHerramientaConfiguration : IEntityTypeConfiguration<InvocacionHerramienta>
{
    public void Configure(EntityTypeBuilder<InvocacionHerramienta> b)
    {
        b.ToTable("InvocacionesHerramientas");
        b.HasKey(x => x.Id);
        b.Ignore(x => x.CostoContabilizado);
        b.HasAlternateKey(x => new { x.OficinaId, x.Id });
        b.HasIndex(x => new { x.OficinaId, x.ClaveIdempotencia }).IsUnique();
        b.HasIndex(x => new { x.EjecucionId, x.Secuencia }).IsUnique();
        b.Property(x => x.Version).IsConcurrencyToken();
        b.Property(x => x.AutorizacionAplicada).HasColumnType("jsonb");
        b.Property(x => x.EfectosExternos).HasColumnType("jsonb");
        b.Property(x => x.CostoReservado).HasPrecision(20, 8);
        b.Property(x => x.CostoConfirmado).HasPrecision(20, 8);
    }
}

public sealed class InvocacionHerramientaRecursoConfiguration : IEntityTypeConfiguration<InvocacionHerramientaRecurso>
{
    public void Configure(EntityTypeBuilder<InvocacionHerramientaRecurso> b)
    {
        b.ToTable("InvocacionesHerramientasRecursos");
        b.HasKey(x => new { x.InvocacionId, x.RolRecurso, x.RecursoId });
        b.Property(x => x.AutorizacionAplicada).HasColumnType("jsonb");
    }
}
