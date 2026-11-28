using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Dtos;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Application.Interfaces;

public interface IPoliticaEnrutamientoMapper : IRegistroMapper<PoliticaEnrutamiento, GuardarPoliticaEnrutamientoDto, PoliticaEnrutamientoDatos, PoliticaEnrutamientoDto>
{
}
