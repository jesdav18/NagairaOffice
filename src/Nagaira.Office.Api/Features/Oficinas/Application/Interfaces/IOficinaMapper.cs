using Nagaira.Office.Features.Oficinas.Application.Dtos;
using Nagaira.Office.Features.Oficinas.Domain.Entities;

namespace Nagaira.Office.Features.Oficinas.Application.Interfaces;

public interface IOficinaMapper
{
    OficinaDto Mapear(Oficina oficina);
}
