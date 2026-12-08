using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

namespace Nagaira.Office.Features.AgentesPermisos.Infrastructure.Persistence;

public sealed class AgentePermisoConfiguration : IEntityTypeConfiguration<AgentePermiso>
{
    public void Configure(EntityTypeBuilder<AgentePermiso> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<AgentePermiso> builder)
    {
        builder.ToTable("AgentesPermisos");
        builder.HasKey(entidad => entidad.Id);
        builder.HasAlternateKey(x => new { x.OficinaId, x.Id });
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.Property(x => x.Restricciones).HasColumnType("jsonb");
        builder.Property(entidad => entidad.AgenteId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.PermisoId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.NivelAutorizacion).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaRegistro).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<AgentePermiso> builder)
    {
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => entidad.AgenteId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Permiso>().WithMany()
            .HasForeignKey(entidad => entidad.PermisoId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
