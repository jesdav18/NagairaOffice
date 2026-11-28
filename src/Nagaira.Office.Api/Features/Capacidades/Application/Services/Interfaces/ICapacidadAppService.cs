using Nagaira.Office.Features.Capacidades.Application.Dtos;
using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Capacidades.Application.Services.Interfaces;

public interface ICapacidadAppService : IRegistroAppService<Guid, GuardarCapacidadDto, CapacidadDto>
{
}
