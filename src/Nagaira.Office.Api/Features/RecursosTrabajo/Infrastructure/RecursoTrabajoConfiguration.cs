using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Oficinas.Domain.Entities;

namespace Nagaira.Office.Features.RecursosTrabajo.Infrastructure;

public sealed class RecursoTrabajoConfiguration : IEntityTypeConfiguration<RecursoTrabajo>
{
    public void Configure(EntityTypeBuilder<RecursoTrabajo> b)
    {
        b.ToTable("RecursosTrabajo");
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.OficinaId, x.Id });
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasOne<Oficina>().WithMany().HasForeignKey(x => x.OficinaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OficinaId, x.Codigo }).IsUnique();
        b.Property(x => x.Codigo).HasColumnType("text").IsRequired();
        b.Property(x => x.Nombre).HasColumnType("text").IsRequired();
        b.Property(x => x.Descripcion).HasColumnType("text");
        b.Property(x => x.Tipo).HasColumnType("text").IsRequired();
        b.Property(x => x.Localizador).HasColumnType("text").IsRequired();
        b.Property(x => x.Configuracion).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CredencialId).HasColumnType("uuid");
        b.Property(x => x.EntornoEjecucionId).HasColumnType("uuid");
        b.Property(x => x.ModoComparticion).HasColumnType("text");
        b.Property(x => x.AgentePropietarioId).HasColumnType("uuid");
    }
}
