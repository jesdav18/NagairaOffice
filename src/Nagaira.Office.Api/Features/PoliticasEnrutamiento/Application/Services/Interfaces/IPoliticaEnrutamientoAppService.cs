using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Dtos;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Application.Services.Interfaces;

public interface IPoliticaEnrutamientoAppService : IRegistroAppService<Guid, GuardarPoliticaEnrutamientoDto, PoliticaEnrutamientoDto>
{
}
