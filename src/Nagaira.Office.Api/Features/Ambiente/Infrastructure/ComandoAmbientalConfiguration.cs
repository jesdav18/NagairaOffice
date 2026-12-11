using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Ambiente.Domain;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class ComandoAmbientalConfiguration : IEntityTypeConfiguration<ComandoAmbiental>
{
    public void Configure(EntityTypeBuilder<ComandoAmbiental> builder)
    {
        builder.ToTable("ComandosAmbientales");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Orden).UseIdentityAlwaysColumn();
        builder.Property(c => c.Operacion).HasConversion<string>();
        builder.Property(c => c.Estado).HasConversion<string>().IsConcurrencyToken();
        builder.Property(c => c.FechaDepuracion).IsConcurrencyToken();
        builder.Property(c => c.Parametros).HasColumnType("jsonb");
        builder.Property(c => c.Resultado).HasColumnType("jsonb");
        builder.HasIndex(c => new { c.OficinaId, c.ClaveIdempotencia })
            .IsUnique().HasDatabaseName("UQ_ComandosAmbientales_Idempotencia");
        builder.HasIndex(c => new { c.OficinaId, c.Orden }, "OrdenUnico")
            .IsUnique().HasDatabaseName("UQ_ComandosAmbientales_Orden");
        builder.HasIndex(c => new { c.OficinaId, c.Orden }, "OrdenPendiente")
            .HasFilter("\"Estado\" = 'PENDIENTE'").HasDatabaseName("IX_ComandosAmbientales_Pendientes");
        builder.HasIndex(c => new { c.OficinaId, c.FechaRecepcion, c.Id })
            .IsDescending(false, true, false).HasDatabaseName("IX_ComandosAmbientales_Historial");
        builder.HasIndex(c => new { c.FechaDepuracionProgramada, c.Id })
            .HasFilter("\"Estado\" <> 'PENDIENTE' AND \"FechaDepuracion\" IS NULL")
            .HasDatabaseName("IX_ComandosAmbientales_Depuracion");
        builder.HasIndex(c => c.UsuarioId).HasDatabaseName("IX_ComandosAmbientales_Usuario");
        builder.HasIndex(c => c.RevisionEsperadaId).HasDatabaseName("IX_ComandosAmbientales_Revision");
        builder.HasIndex(c => new { c.OficinaId, c.SesionEsperadaId }).HasDatabaseName("IX_ComandosAmbientales_SesionEsperada");
        builder.HasIndex(c => new { c.OficinaId, c.SesionResultadoId }).HasDatabaseName("IX_ComandosAmbientales_SesionResultado");
    }
}
