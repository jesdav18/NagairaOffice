using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Mensajes.Domain.Services.Interfaces;

public interface IMensajeDomainService : IRegistroDomainService<Mensaje, Guid, MensajeDatos>
{
}
