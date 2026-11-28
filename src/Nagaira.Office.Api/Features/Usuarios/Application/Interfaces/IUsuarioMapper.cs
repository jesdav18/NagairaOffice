using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Usuarios.Application.Dtos;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.Usuarios.Application.Interfaces;

public interface IUsuarioMapper : IRegistroMapper<Usuario, GuardarUsuarioDto, UsuarioDatos, UsuarioDto>
{
}
