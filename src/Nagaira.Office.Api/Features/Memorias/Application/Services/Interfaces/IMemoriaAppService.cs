using Nagaira.Office.Features.Memorias.Application.Dtos;
using Nagaira.Office.Features.Memorias.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Memorias.Application.Services.Interfaces;

public interface IMemoriaAppService : IRegistroAppService<Guid, GuardarMemoriaDto, MemoriaDto>
{
}
