using Nagaira.Office.Features.Usuarios.Application.Dtos;
using Nagaira.Office.Features.Usuarios.Application.Interfaces;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.Usuarios.Infrastructure.Mappers;

public sealed class UsuarioMapper : IUsuarioMapper
{
    public UsuarioDatos MapearDatos(GuardarUsuarioDto solicitud)
    {
        return new UsuarioDatos(
            solicitud.Nombre,
            solicitud.Email,
            solicitud.IdentidadExterna);
    }

    public UsuarioDto MapearRespuesta(Usuario entidad)
    {
        return new UsuarioDto(
            entidad.Id,
            entidad.Nombre,
            entidad.Email,
            entidad.IdentidadExterna,
            entidad.Activo,
            entidad.FechaCreacion);
    }
}
