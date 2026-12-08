using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.Oficinas.Domain.Entities;

namespace Nagaira.Office.Features.EntornosEjecucion.Infrastructure;

public sealed class EntornoEjecucionConfiguration : IEntityTypeConfiguration<EntornoEjecucion>
{
    public void Configure(EntityTypeBuilder<EntornoEjecucion> b)
    {
        b.ToTable("EntornosEjecucion");
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.OficinaId, x.Id });
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasOne<Oficina>().WithMany().HasForeignKey(x => x.OficinaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OficinaId, x.Codigo }).IsUnique();
        b.Property(x => x.Codigo).HasColumnType("text").IsRequired();
        b.Property(x => x.Nombre).HasColumnType("text").IsRequired();
        b.Property(x => x.TipoAdaptador).HasColumnType("text").IsRequired();
        b.Property(x => x.Configuracion).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CredencialId).HasColumnType("uuid");
        b.Property(x => x.LimiteCpuMillicores).HasColumnType("integer").IsRequired();
        b.Property(x => x.LimiteMemoriaBytes).HasColumnType("bigint").IsRequired();
        b.Property(x => x.LimiteDiscoBytes).HasColumnType("bigint").IsRequired();
        b.Property(x => x.LimiteProcesos).HasColumnType("integer").IsRequired();
        b.Property(x => x.TiempoMaximoSegundos).HasColumnType("integer").IsRequired();
        b.Property(x => x.PoliticaRed).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.PoliticaArchivos).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.PoliticaOperaciones).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.VariablesEntorno).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.ModoPersistencia).HasColumnType("text").IsRequired();
        b.Property(x => x.RetencionSegundos).HasColumnType("integer").IsRequired();
    }
}
