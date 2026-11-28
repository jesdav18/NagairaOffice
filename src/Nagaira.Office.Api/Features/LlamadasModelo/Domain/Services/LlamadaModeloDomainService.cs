using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Repositories;
using Nagaira.Office.Features.LlamadasModelo.Domain.Services.Interfaces;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.LlamadasModelo.Domain.Services;

public sealed class LlamadaModeloDomainService(
    ILlamadaModeloRepository repository,
    IntegridadReferencias referencias,
    IntegridadCoherencia coherencia,
    TimeProvider timeProvider)
    : RegistroDomainService<LlamadaModelo, Guid, LlamadaModeloDatos>(repository, timeProvider), ILlamadaModeloDomainService
{
    protected override LlamadaModelo CrearEntidad(LlamadaModeloDatos datos, DateTimeOffset fecha)
    {
        return LlamadaModelo.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(LlamadaModelo entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        await referencias.ExigirAsync<Ejecucion>(registro => registro.Id == entidad.EjecucionId && registro.OficinaId == entidad.OficinaId, "EjecucionId", cancellationToken);
        await referencias.ExigirAsync<Modelo>(registro => registro.Id == entidad.ModeloId && registro.ProveedorId == entidad.ProveedorId, "ModeloId", cancellationToken);
        await referencias.ExigirAsync<Proveedor>(registro => registro.Id == entidad.ProveedorId, "ProveedorId", cancellationToken);
        await referencias.ExigirAsync<ProveedorCredencial>(registro => registro.Id == entidad.ProveedorCredencialId && registro.OficinaId == entidad.OficinaId && registro.ProveedorId == entidad.ProveedorId, "ProveedorCredencialId", cancellationToken);
        await referencias.ExigirAsync<PoliticaEnrutamiento>(registro => registro.Id == entidad.PoliticaEnrutamientoId, "PoliticaEnrutamientoId", cancellationToken);
        await coherencia.ValidarLlamadaAsync(entidad, cancellationToken);
    }
}
