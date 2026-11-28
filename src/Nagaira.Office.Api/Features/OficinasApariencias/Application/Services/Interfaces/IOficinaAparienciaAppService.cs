using Nagaira.Office.Features.OficinasApariencias.Application.Dtos;
using Nagaira.Office.Features.OficinasApariencias.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.OficinasApariencias.Application.Services.Interfaces;

public interface IOficinaAparienciaAppService : IRegistroAppService<Guid, GuardarOficinaAparienciaDto, OficinaAparienciaDto>
{
}
