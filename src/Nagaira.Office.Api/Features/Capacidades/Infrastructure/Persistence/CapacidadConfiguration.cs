using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Capacidades.Domain.Entities;

namespace Nagaira.Office.Features.Capacidades.Infrastructure.Persistence;

public sealed class CapacidadConfiguration : IEntityTypeConfiguration<Capacidad>
{
    public void Configure(EntityTypeBuilder<Capacidad> builder)
    {
        builder.ToTable("Capacidades");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.Nombre).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Codigo).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Descripcion).HasColumnType("text").IsConcurrencyToken();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }
}
