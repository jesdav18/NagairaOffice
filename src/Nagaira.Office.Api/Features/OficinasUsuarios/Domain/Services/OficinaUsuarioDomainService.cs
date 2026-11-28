using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Repositories;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.OficinasUsuarios.Domain.Services;

public sealed class OficinaUsuarioDomainService(
    IOficinaUsuarioRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<OficinaUsuario, OficinaUsuarioClave, OficinaUsuarioDatos>(repository, timeProvider), IOficinaUsuarioDomainService
{
    protected override OficinaUsuario CrearEntidad(OficinaUsuarioDatos datos, DateTimeOffset fecha)
    {
        return OficinaUsuario.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(OficinaUsuario entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        await referencias.ExigirAsync<Usuario>(registro => registro.Id == entidad.UsuarioId, "UsuarioId", cancellationToken);
    }
}
