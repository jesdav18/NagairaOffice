using Nagaira.Office.Features.Memorias.Application.Dtos;
using Nagaira.Office.Features.Memorias.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Memorias.Application.Interfaces;

public interface IMemoriaMapper : IRegistroMapper<Memoria, GuardarMemoriaDto, MemoriaDatos, MemoriaDto>
{
}
