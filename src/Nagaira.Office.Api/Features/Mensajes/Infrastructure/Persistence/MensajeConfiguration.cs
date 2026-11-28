using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Mensajes.Domain.Entities;

namespace Nagaira.Office.Features.Mensajes.Infrastructure.Persistence;

public sealed class MensajeConfiguration : IEntityTypeConfiguration<Mensaje>
{
    public void Configure(EntityTypeBuilder<Mensaje> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<Mensaje> builder)
    {
        builder.ToTable("Mensajes");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.ConversacionId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.AgenteEmisorId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Contenido).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaEnvio).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<Mensaje> builder)
    {
        builder.HasOne<Conversacion>().WithMany()
            .HasForeignKey(entidad => entidad.ConversacionId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => entidad.AgenteEmisorId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ConversacionParticipante>().WithMany()
            .HasForeignKey(entidad => new { entidad.ConversacionId, entidad.AgenteEmisorId })
            .HasPrincipalKey(principal => new { principal.ConversacionId, principal.AgenteId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
