using Nagaira.Office.Features.OficinasUsuarios.Application.Dtos;
using Nagaira.Office.Features.OficinasUsuarios.Application.Interfaces;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;

namespace Nagaira.Office.Features.OficinasUsuarios.Infrastructure.Mappers;

public sealed class OficinaUsuarioMapper : IOficinaUsuarioMapper
{
    public OficinaUsuarioDatos MapearDatos(GuardarOficinaUsuarioDto solicitud)
    {
        return new OficinaUsuarioDatos(
            solicitud.OficinaId,
            solicitud.UsuarioId,
            solicitud.Rol);
    }

    public OficinaUsuarioDto MapearRespuesta(OficinaUsuario entidad)
    {
        return new OficinaUsuarioDto(
            entidad.OficinaId,
            entidad.UsuarioId,
            entidad.Rol,
            entidad.Activo,
            entidad.FechaIngreso);
    }
}
