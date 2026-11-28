using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Usuarios.Application.Dtos;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.Usuarios.Application.Services.Interfaces;

public interface IUsuarioAppService : IRegistroAppService<Guid, GuardarUsuarioDto, UsuarioDto>
{
}
