using Nagaira.Office.Features.OficinasApariencias.Application.Dtos;
using Nagaira.Office.Features.OficinasApariencias.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.OficinasApariencias.Application.Interfaces;

public interface IOficinaAparienciaMapper : IRegistroMapper<OficinaApariencia, GuardarOficinaAparienciaDto, OficinaAparienciaDatos, OficinaAparienciaDto>
{
}
