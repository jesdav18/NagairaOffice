using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Solicitudes.Domain.Repositories;

public interface ISolicitudRepository : IRegistroRepository<Solicitud, Guid>
{
}
