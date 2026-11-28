using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Solicitudes.Domain.Services.Interfaces;

public interface ISolicitudDomainService : IRegistroDomainService<Solicitud, Guid, SolicitudDatos>
{
}
