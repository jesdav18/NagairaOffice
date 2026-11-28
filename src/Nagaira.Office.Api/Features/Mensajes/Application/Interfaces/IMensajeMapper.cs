using Nagaira.Office.Features.Mensajes.Application.Dtos;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Mensajes.Application.Interfaces;

public interface IMensajeMapper : IRegistroMapper<Mensaje, GuardarMensajeDto, MensajeDatos, MensajeDto>
{
}
