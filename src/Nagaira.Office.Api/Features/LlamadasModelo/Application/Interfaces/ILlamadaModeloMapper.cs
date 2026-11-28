using Nagaira.Office.Features.LlamadasModelo.Application.Dtos;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.LlamadasModelo.Application.Interfaces;

public interface ILlamadaModeloMapper : IRegistroMapper<LlamadaModelo, GuardarLlamadaModeloDto, LlamadaModeloDatos, LlamadaModeloDto>
{
}
