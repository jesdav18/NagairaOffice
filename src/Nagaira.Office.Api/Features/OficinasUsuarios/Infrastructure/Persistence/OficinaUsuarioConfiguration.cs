using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Usuarios.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;

namespace Nagaira.Office.Features.OficinasUsuarios.Infrastructure.Persistence;

public sealed class OficinaUsuarioConfiguration : IEntityTypeConfiguration<OficinaUsuario>
{
    public void Configure(EntityTypeBuilder<OficinaUsuario> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<OficinaUsuario> builder)
    {
        builder.ToTable("OficinasUsuarios");
        builder.HasKey(entidad => new { entidad.OficinaId, entidad.UsuarioId });
        builder.Property(entidad => entidad.OficinaId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.UsuarioId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.Rol).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaIngreso).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<OficinaUsuario> builder)
    {
        builder.HasOne<Oficina>().WithMany()
            .HasForeignKey(entidad => entidad.OficinaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(entidad => entidad.UsuarioId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
