using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Infrastructure.Persistence;

public sealed class ConversacionParticipanteConfiguration : IEntityTypeConfiguration<ConversacionParticipante>
{
    public void Configure(EntityTypeBuilder<ConversacionParticipante> builder)
    {
        ConfigurarPropiedades(builder);
        ConfigurarRelaciones(builder);
    }

    private static void ConfigurarPropiedades(EntityTypeBuilder<ConversacionParticipante> builder)
    {
        builder.ToTable("ConversacionesParticipantes");
        builder.HasKey(entidad => new { entidad.ConversacionId, entidad.AgenteId });
        builder.Property(entidad => entidad.OficinaId).HasColumnType("uuid").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.ConversacionId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.AgenteId).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.FechaIngreso).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }

    private static void ConfigurarRelaciones(EntityTypeBuilder<ConversacionParticipante> builder)
    {
        builder.HasOne<Oficina>().WithMany()
            .HasForeignKey(entidad => entidad.OficinaId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Conversacion>().WithMany()
            .HasForeignKey(entidad => entidad.ConversacionId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => entidad.AgenteId)
            .HasPrincipalKey(principal => principal.Id)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Conversacion>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.ConversacionId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Agente>().WithMany()
            .HasForeignKey(entidad => new { entidad.OficinaId, entidad.AgenteId })
            .HasPrincipalKey(principal => new { principal.OficinaId, principal.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
