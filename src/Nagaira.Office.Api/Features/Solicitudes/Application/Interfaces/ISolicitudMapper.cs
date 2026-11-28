using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Solicitudes.Application.Dtos;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Solicitudes.Application.Interfaces;

public interface ISolicitudMapper : IRegistroMapper<Solicitud, GuardarSolicitudDto, SolicitudDatos, SolicitudDto>
{
}
