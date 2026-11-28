using Nagaira.Office.Features.Agentes.Application.Dtos;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Agentes.Application.Services.Interfaces;

public interface IAgenteAppService : IRegistroAppService<Guid, GuardarAgenteDto, AgenteDto>
{
}
