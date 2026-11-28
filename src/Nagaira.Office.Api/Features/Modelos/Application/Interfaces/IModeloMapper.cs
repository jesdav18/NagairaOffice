using Nagaira.Office.Features.Modelos.Application.Dtos;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Modelos.Application.Interfaces;

public interface IModeloMapper : IRegistroMapper<Modelo, GuardarModeloDto, ModeloDatos, ModeloDto>
{
}
