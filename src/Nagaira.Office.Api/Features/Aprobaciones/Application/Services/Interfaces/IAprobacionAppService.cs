using Nagaira.Office.Features.Aprobaciones.Application.Dtos;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Aprobaciones.Application.Services.Interfaces;

public interface IAprobacionAppService : IRegistroAppService<Guid, GuardarAprobacionDto, AprobacionDto>
{
}
