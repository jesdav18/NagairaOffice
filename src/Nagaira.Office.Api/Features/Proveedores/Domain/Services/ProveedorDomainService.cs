using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Domain.Repositories;
using Nagaira.Office.Features.Proveedores.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Proveedores.Domain.Services;

public sealed class ProveedorDomainService(
    IProveedorRepository repository,
    TimeProvider timeProvider)
    : RegistroDomainService<Proveedor, Guid, ProveedorDatos>(repository, timeProvider), IProveedorDomainService
{
    protected override Proveedor CrearEntidad(ProveedorDatos datos, DateTimeOffset fecha)
    {
        return Proveedor.Crear(datos, fecha);
    }

    protected override Task ValidarRelacionesAsync(Proveedor entidad, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
