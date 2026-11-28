using Nagaira.Office.Features.Aprobaciones.Application.Dtos;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Aprobaciones.Application.Interfaces;

public interface IAprobacionMapper : IRegistroMapper<Aprobacion, GuardarAprobacionDto, AprobacionDatos, AprobacionDto>
{
}
