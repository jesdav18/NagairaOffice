using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    public async Task<object> ListarPagina(Guid oficina, Guid usuario, int pagina, CancellationToken ct)
    {
        const int tamanoPagina = 100;
        Exigir(pagina >= 0 && pagina <= int.MaxValue / tamanoPagina,
            "La pagina solicitada no es valida.");
        var filas = await db.Set<Conversacion>().AsNoTracking()
            .Where(conversacion => conversacion.OficinaId == oficina
                && conversacion.UsuarioCreadorId == usuario && conversacion.PoliticaOrquestacionId != null)
            .OrderByDescending(conversacion => conversacion.FechaCreacion).ThenBy(conversacion => conversacion.Id)
            .Skip(pagina * tamanoPagina).Take(tamanoPagina + 1)
            .Select(conversacion => new
            {
                conversacion.Id,
                conversacion.SolicitudId,
                conversacion.Estado,
                conversacion.FechaCreacion,
                EstadoSolicitud = db.Set<Solicitud>().Where(solicitud => solicitud.Id == conversacion.SolicitudId)
                    .Select(solicitud => solicitud.Estado).FirstOrDefault(),
                Objetivo = db.Set<Mensaje>().Where(mensaje => mensaje.ConversacionId == conversacion.Id
                    && mensaje.ClaveOperacion == "objetivo").Select(mensaje => mensaje.Contenido).FirstOrDefault()
            }).ToArrayAsync(ct);
        return new { items = filas.Take(tamanoPagina), hayMas = filas.Length > tamanoPagina };
    }
}
