using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.Oficinas.Domain.Entities;

namespace Nagaira.Office.Features.AccionesHerramientas.Infrastructure;

public sealed class AccionHerramientaConfiguration : IEntityTypeConfiguration<AccionHerramienta>
{
    public void Configure(EntityTypeBuilder<AccionHerramienta> b)
    {
        b.ToTable("AccionesHerramientas");
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.OficinaId, x.Id });
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasOne<Oficina>().WithMany().HasForeignKey(x => x.OficinaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OficinaId, x.HerramientaId, x.Codigo, x.Version }).IsUnique();
        b.Property(x => x.HerramientaId).HasColumnType("uuid").IsRequired();
        b.Property(x => x.Codigo).HasColumnType("text").IsRequired();
        b.Property(x => x.Version).HasColumnType("integer").IsRequired();
        b.Property(x => x.Nombre).HasColumnType("text").IsRequired();
        b.Property(x => x.Descripcion).HasColumnType("text").IsRequired();
        b.Property(x => x.EsquemaEntrada).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.EsquemaSalida).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.ConfiguracionOperacion).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.RolesRecursos).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.RequiereRecurso).HasColumnType("boolean").IsRequired();
        b.Property(x => x.RequiereEntorno).HasColumnType("boolean").IsRequired();
        b.Property(x => x.PermisoRequeridoId).HasColumnType("uuid").IsRequired();
        b.Property(x => x.ClaseEfecto).HasColumnType("text").IsRequired();
        b.Property(x => x.ModoIdempotencia).HasColumnType("text").IsRequired();
        b.Property(x => x.TimeoutSegundos).HasColumnType("integer").IsRequired();
        b.Property(x => x.MaxResultadoBytes).HasColumnType("bigint").IsRequired();
    }
}
