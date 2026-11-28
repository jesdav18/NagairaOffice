using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.Usuarios.Infrastructure.Persistence;

public sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("Usuarios");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.Nombre).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Email).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.IdentidadExterna).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaCreacion).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }
}
