using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Repositories;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.ModelosCapacidades.Domain.Services;

public sealed class ModeloCapacidadDomainService(
    IModeloCapacidadRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<ModeloCapacidad, ModeloCapacidadClave, ModeloCapacidadDatos>(repository, timeProvider), IModeloCapacidadDomainService
{
    protected override ModeloCapacidad CrearEntidad(ModeloCapacidadDatos datos, DateTimeOffset fecha)
    {
        return ModeloCapacidad.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(ModeloCapacidad entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Modelo>(registro => registro.Id == entidad.ModeloId, "ModeloId", cancellationToken);
        await referencias.ExigirAsync<Capacidad>(registro => registro.Id == entidad.CapacidadId, "CapacidadId", cancellationToken);
    }
}
