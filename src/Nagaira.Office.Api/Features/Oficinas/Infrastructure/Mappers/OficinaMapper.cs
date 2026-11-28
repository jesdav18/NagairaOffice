using Nagaira.Office.Features.Oficinas.Application.Dtos;
using Nagaira.Office.Features.Oficinas.Application.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Entities;

namespace Nagaira.Office.Features.Oficinas.Infrastructure.Mappers;

public sealed class OficinaMapper : IOficinaMapper
{
    public OficinaDto Mapear(Oficina oficina)
    {
        return new OficinaDto(
            oficina.Id,
            oficina.Nombre,
            oficina.Descripcion,
            oficina.Activo,
            oficina.PoliticaEnrutamientoId,
            oficina.AgenteOrquestadorId,
            oficina.FechaCreacion,
            oficina.FechaModificacion);
    }
}
