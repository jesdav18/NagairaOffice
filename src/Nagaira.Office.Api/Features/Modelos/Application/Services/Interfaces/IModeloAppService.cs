using Nagaira.Office.Features.Modelos.Application.Dtos;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Modelos.Application.Services.Interfaces;

public interface IModeloAppService : IRegistroAppService<Guid, GuardarModeloDto, ModeloDto>
{
}
