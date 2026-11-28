using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;

namespace Nagaira.Office.Features.EventosEjecucion.Infrastructure.Persistence;

public sealed class EventoEjecucionConfiguration : IEntityTypeConfiguration<EventoEjecucion>
{
    public void Configure(EntityTypeBuilder<EventoEjecucion> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<EventoEjecucion> builder)
    {
        builder.ToTable("EventosEjecucion");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.EjecucionId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Tipo).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Detalle).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaEvento).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<EventoEjecucion> builder)
    {
        builder.HasOne<Ejecucion>().WithMany()
            .HasForeignKey(entidad => entidad.EjecucionId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
