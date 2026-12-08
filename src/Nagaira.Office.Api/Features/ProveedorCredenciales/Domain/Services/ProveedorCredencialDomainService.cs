using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Repositories;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Services.Interfaces;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.ProveedorCredenciales.Domain.Services;

public sealed class ProveedorCredencialDomainService(
    IProveedorCredencialRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<ProveedorCredencial, Guid, ProveedorCredencialDatos>(repository, timeProvider), IProveedorCredencialDomainService
{
    protected override ProveedorCredencial CrearEntidad(ProveedorCredencialDatos datos, DateTimeOffset fecha)
    {
        return ProveedorCredencial.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(ProveedorCredencial entidad, CancellationToken cancellationToken)
    {
        if (entidad.ProveedorId.HasValue)
        {
            await referencias.ExigirAsync<Proveedor>(registro => registro.Id == entidad.ProveedorId, "ProveedorId", cancellationToken);
        }
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
    }
}
