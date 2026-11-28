using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.Usuarios.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Agentes.Domain.Entities;

namespace Nagaira.Office.Features.Agentes.Infrastructure.Persistence;

public sealed class AgenteConfiguration : IEntityTypeConfiguration<Agente>
{
    public void Configure(EntityTypeBuilder<Agente> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<Agente> builder)
    {
        builder.ToTable("Agentes");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.OficinaId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.PoliticaEnrutamientoId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.UsuarioId).HasColumnType("uuid").IsConcurrencyToken();
        builder.Property(entidad => entidad.Nombre).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Descripcion).HasColumnType("text").IsConcurrencyToken();
        builder.Property(entidad => entidad.Tipo).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Instrucciones).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaCreacion).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaModificacion).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<Agente> builder)
    {
        builder.HasOne<Oficina>().WithMany()
            .HasForeignKey(entidad => entidad.OficinaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PoliticaEnrutamiento>().WithMany()
            .HasForeignKey(entidad => entidad.PoliticaEnrutamientoId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(entidad => entidad.UsuarioId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
