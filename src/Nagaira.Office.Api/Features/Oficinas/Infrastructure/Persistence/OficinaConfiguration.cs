
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Oficinas.Domain.Entities;

namespace Nagaira.Office.Features.Oficinas.Infrastructure.Persistence;

public sealed class OficinaConfiguration : IEntityTypeConfiguration<Oficina>
{
    public void Configure(EntityTypeBuilder<Oficina> builder)
    {
        builder.ToTable("Oficinas");
        builder.HasKey(oficina => oficina.Id);
        builder.Property(oficina => oficina.Id).ValueGeneratedNever();
        builder.Property(oficina => oficina.Nombre).HasColumnType("text").IsRequired();
        builder.Property(oficina => oficina.Descripcion).HasColumnType("text");
        builder.Property(oficina => oficina.Activo).IsConcurrencyToken();
        builder.Property(oficina => oficina.FechaCreacion).HasColumnType("timestamp with time zone");
        builder.Property(oficina => oficina.FechaModificacion)
            .HasColumnType("timestamp with time zone")
            .IsConcurrencyToken();
        builder.Property(oficina => oficina.PoliticaEnrutamientoId).HasColumnType("uuid");
        builder.Property(oficina => oficina.AgenteOrquestadorId).HasColumnType("uuid");
        builder.HasQueryFilter(oficina => oficina.Activo);
        builder.HasOne<PoliticaEnrutamiento>().WithMany()
            .HasForeignKey(entidad => entidad.PoliticaEnrutamientoId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => entidad.AgenteOrquestadorId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => new { entidad.Id, entidad.AgenteOrquestadorId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
