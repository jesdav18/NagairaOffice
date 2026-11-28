using Nagaira.Office.Features.ModelosCapacidades.Application.Dtos;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.ModelosCapacidades.Application.Services.Interfaces;

public interface IModeloCapacidadAppService : IRegistroAppService<ModeloCapacidadClave, GuardarModeloCapacidadDto, ModeloCapacidadDto>
{
}
