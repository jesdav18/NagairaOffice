using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Aprobaciones.Domain.Services.Interfaces;

public interface IAprobacionDomainService : IRegistroDomainService<Aprobacion, Guid, AprobacionDatos>
{
}
