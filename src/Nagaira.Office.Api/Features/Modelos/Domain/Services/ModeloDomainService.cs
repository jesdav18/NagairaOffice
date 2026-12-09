using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Repositories;
using Nagaira.Office.Features.Modelos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Modelos.Domain.Services;

public sealed class ModeloDomainService(
    IModeloRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider, IReglasRuntimeModelo? runtime = null)
    : RegistroDomainService<Modelo, Guid, ModeloDatos>(repository, timeProvider), IModeloDomainService
{
    protected override Modelo CrearEntidad(ModeloDatos datos, DateTimeOffset fecha)
    {
        return Modelo.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Modelo entidad, CancellationToken cancellationToken)
    {
        (runtime ?? new ReglasRuntimeModelo()).Validar(entidad);
        await referencias.ExigirAsync<Proveedor>(registro => registro.Id == entidad.ProveedorId, "ProveedorId", cancellationToken);
    }
}
