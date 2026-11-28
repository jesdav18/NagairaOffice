using Nagaira.Office.Features.LlamadasModelo.Application.Dtos;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.LlamadasModelo.Application.Services.Interfaces;

public interface ILlamadaModeloAppService : IRegistroAppService<Guid, GuardarLlamadaModeloDto, LlamadaModeloDto>
{
}
