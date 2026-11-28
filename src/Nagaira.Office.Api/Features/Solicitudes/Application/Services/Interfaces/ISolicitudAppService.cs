using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Solicitudes.Application.Dtos;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Solicitudes.Application.Services.Interfaces;

public interface ISolicitudAppService : IRegistroAppService<Guid, GuardarSolicitudDto, SolicitudDto>
{
}
