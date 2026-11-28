using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;

namespace Nagaira.Office.Features.ModelosCapacidades.Infrastructure.Persistence;

public sealed class ModeloCapacidadConfiguration : IEntityTypeConfiguration<ModeloCapacidad>
{
    public void Configure(EntityTypeBuilder<ModeloCapacidad> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<ModeloCapacidad> builder)
    {
        builder.ToTable("ModelosCapacidades");
        builder.HasKey(entidad => new { entidad.ModeloId, entidad.CapacidadId });
        builder.Property(entidad => entidad.ModeloId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.CapacidadId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.OrigenDato).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaVerificacion).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<ModeloCapacidad> builder)
    {
        builder.HasOne<Modelo>().WithMany()
            .HasForeignKey(entidad => entidad.ModeloId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Capacidad>().WithMany()
            .HasForeignKey(entidad => entidad.CapacidadId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
