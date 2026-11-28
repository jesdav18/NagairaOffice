using Nagaira.Office.Features.ModelosCapacidades.Application.Dtos;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.ModelosCapacidades.Application.Interfaces;

public interface IModeloCapacidadMapper : IRegistroMapper<ModeloCapacidad, GuardarModeloCapacidadDto, ModeloCapacidadDatos, ModeloCapacidadDto>
{
}
