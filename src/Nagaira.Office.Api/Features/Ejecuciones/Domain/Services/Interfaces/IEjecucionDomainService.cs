using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ejecuciones.Domain.Services.Interfaces;

public interface IEjecucionDomainService : IRegistroDomainService<Ejecucion, Guid, EjecucionDatos>
{
}
