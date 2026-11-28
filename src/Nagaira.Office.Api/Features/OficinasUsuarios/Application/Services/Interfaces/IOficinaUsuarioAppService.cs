using Nagaira.Office.Features.OficinasUsuarios.Application.Dtos;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.OficinasUsuarios.Application.Services.Interfaces;

public interface IOficinaUsuarioAppService : IRegistroAppService<OficinaUsuarioClave, GuardarOficinaUsuarioDto, OficinaUsuarioDto>
{
}
