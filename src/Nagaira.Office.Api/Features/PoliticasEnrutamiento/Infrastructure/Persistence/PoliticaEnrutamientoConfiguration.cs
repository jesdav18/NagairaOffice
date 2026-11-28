using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Infrastructure.Persistence;

public sealed class PoliticaEnrutamientoConfiguration : IEntityTypeConfiguration<PoliticaEnrutamiento>
{
    public void Configure(EntityTypeBuilder<PoliticaEnrutamiento> builder)
    {
        builder.ToTable("PoliticasEnrutamiento");
        builder.HasKey(entidad => entidad.Id);
        builder.Property(entidad => entidad.Id).HasColumnType("uuid").ValueGeneratedNever().IsRequired();
        builder.Property(entidad => entidad.Nombre).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Descripcion).HasColumnType("text").IsConcurrencyToken();
        builder.Property(entidad => entidad.Estrategia).HasColumnType("text").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.PermitirFallback).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.IntentosMaximos).HasColumnType("integer").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.Activo).HasColumnType("boolean").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaCreacion).HasColumnType("timestamp with time zone").IsConcurrencyToken().IsRequired();
        builder.Property(entidad => entidad.FechaModificacion).HasColumnType("timestamp with time zone").IsConcurrencyToken();
        builder.Ignore(entidad => entidad.Clave);
        builder.Ignore(entidad => entidad.Disponible);
        builder.Ignore(entidad => entidad.BajaLogica);
        builder.HasQueryFilter(entidad => entidad.Activo);
    }
}
