using Nagaira.Office.Features.OficinasUsuarios.Application.Dtos;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.OficinasUsuarios.Application.Interfaces;

public interface IOficinaUsuarioMapper : IRegistroMapper<OficinaUsuario, GuardarOficinaUsuarioDto, OficinaUsuarioDatos, OficinaUsuarioDto>
{
}
