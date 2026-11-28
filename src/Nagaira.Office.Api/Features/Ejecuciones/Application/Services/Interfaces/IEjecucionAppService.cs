using Nagaira.Office.Features.Ejecuciones.Application.Dtos;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Ejecuciones.Application.Services.Interfaces;

public interface IEjecucionAppService : IRegistroAppService<Guid, GuardarEjecucionDto, EjecucionDto>
{
}
