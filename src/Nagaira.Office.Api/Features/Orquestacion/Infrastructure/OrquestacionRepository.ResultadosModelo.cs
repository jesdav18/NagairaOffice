using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task<bool> TieneResultadoModeloConfirmado(LlamadaModelo? llamada, CancellationToken ct)
    {
        if (llamada?.FechaHoraFin is null)
        {
            return false;
        }

        var artefacto = await db.Set<Artefacto>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.EjecucionId == llamada.EjecucionId
                && x.Nombre == "respuesta-modelo:" + llamada.Id, ct);
        if (artefacto is null || !artefacto.Ubicacion.StartsWith("json:", StringComparison.Ordinal)
            || JsonOperacion.Hash(artefacto.Ubicacion[5..]) != artefacto.HashContenido)
        {
            return false;
        }

        var evidencia = EvidenciaGeneracion.Leer(artefacto.Ubicacion[5..],
            llamada.Estado, llamada.ErrorCodigo);
        return evidencia.Resultado.Estado != EstadoGeneracion.Incierto;
    }
}
