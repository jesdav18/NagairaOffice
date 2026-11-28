using Nagaira.Office.Features.Conversaciones.Application.Dtos;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Conversaciones.Application.Services.Interfaces;

public interface IConversacionAppService : IRegistroAppService<Guid, GuardarConversacionDto, ConversacionDto>
{
}
