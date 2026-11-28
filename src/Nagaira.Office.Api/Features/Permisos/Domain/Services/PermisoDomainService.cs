using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Repositories;
using Nagaira.Office.Features.Permisos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Permisos.Domain.Services;

public sealed class PermisoDomainService(
    IPermisoRepository repository,
    TimeProvider timeProvider)
    : RegistroDomainService<Permiso, Guid, PermisoDatos>(repository, timeProvider), IPermisoDomainService
{
    protected override Permiso CrearEntidad(PermisoDatos datos, DateTimeOffset fecha)
    {
        return Permiso.Crear(datos, fecha);
    }

    protected override Task ValidarRelacionesAsync(Permiso entidad, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
