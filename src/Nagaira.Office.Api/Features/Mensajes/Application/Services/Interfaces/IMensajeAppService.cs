using Nagaira.Office.Features.Mensajes.Application.Dtos;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Mensajes.Application.Services.Interfaces;

public interface IMensajeAppService : IRegistroAppService<Guid, GuardarMensajeDto, MensajeDto>
{
}
