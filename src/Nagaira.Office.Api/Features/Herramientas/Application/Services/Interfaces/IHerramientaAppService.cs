using Nagaira.Office.Features.Herramientas.Application.Dtos;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Herramientas.Application.Services.Interfaces;

public interface IHerramientaAppService : IRegistroAppService<Guid, GuardarHerramientaDto, HerramientaDto>
{
}
