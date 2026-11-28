using Nagaira.Office.Features.Herramientas.Application.Dtos;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Herramientas.Application.Interfaces;

public interface IHerramientaMapper : IRegistroMapper<Herramienta, GuardarHerramientaDto, HerramientaDatos, HerramientaDto>
{
}
