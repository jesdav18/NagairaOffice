using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;

namespace Nagaira.Office.Features.AgentesModelos.Infrastructure.Persistence;

public sealed class AgenteModeloConfiguration : IEntityTypeConfiguration<AgenteModelo>
{
    public void Configure(EntityTypeBuilder<AgenteModelo> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<AgenteModelo> builder)
    {
        builder.ToTable("AgentesModelos");
        builder.HasKey(entidad => new { entidad.AgenteId, entidad.ModeloId });
        builder.Property(entidad => entidad.AgenteId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.ModeloId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Predeterminado).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Prioridad).HasColumnType("integer").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaRegistro).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaModificacion).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<AgenteModelo> builder)
    {
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => entidad.AgenteId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Modelo>().WithMany()
            .HasForeignKey(entidad => entidad.ModeloId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entidad => entidad.AgenteId).IsUnique().HasFilter("\"Activo\" AND \"Predeterminado\"");
    }
}
