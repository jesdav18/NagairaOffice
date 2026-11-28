using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Usuarios.Domain.Entities;
using Nagaira.Office.Features.Usuarios.Domain.Repositories;
using Nagaira.Office.Features.Usuarios.Domain.Services.Interfaces;

namespace Nagaira.Office.Features.Usuarios.Domain.Services;

public sealed class UsuarioDomainService(
    IUsuarioRepository repository,
    TimeProvider timeProvider)
    : RegistroDomainService<Usuario, Guid, UsuarioDatos>(repository, timeProvider), IUsuarioDomainService
{
    protected override Usuario CrearEntidad(UsuarioDatos datos, DateTimeOffset fecha)
    {
        return Usuario.Crear(datos, fecha);
    }

    protected override Task ValidarRelacionesAsync(Usuario entidad, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
