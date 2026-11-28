using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Mensajes.Domain.Repositories;

public interface IMensajeRepository : IRegistroRepository<Mensaje, Guid>
{
}
