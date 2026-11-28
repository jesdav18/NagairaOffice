using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Conversaciones.Domain.Services.Interfaces;

public interface IConversacionDomainService : IRegistroDomainService<Conversacion, Guid, ConversacionDatos>
{
}
