using Nagaira.Office.Features.Ejecuciones.Application.Dtos;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Ejecuciones.Application.Interfaces;

public interface IEjecucionMapper : IRegistroMapper<Ejecucion, GuardarEjecucionDto, EjecucionDatos, EjecucionDto>
{
}
