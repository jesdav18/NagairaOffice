using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.AgentRuntime.Application;
using Nagaira.Office.Features.AgentRuntime.Domain;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Mensajes.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    public async Task ConsultarContextoAsync(PasoRuntime paso, ConsultaContexto consulta, CancellationToken ct)
    {
        var ejecucion = await EjecucionRuntime(paso, ct);
        await ExigirTurno(ejecucion, ct);
        var conversacion = await db.Set<Conversacion>().AsNoTracking()
            .SingleAsync(x => x.Id == ejecucion.ConversacionId, ct);
        Exigir(conversacion.Estado == "ACTIVA", "La conversacion no admite consultas de contexto.");
        var archivo = await db.Set<Artefacto>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == consulta.ArchivoId && x.OficinaId == paso.OficinaId
                && x.EjecucionId == paso.EjecucionId && x.Nombre.StartsWith("archivo-contexto:"), ct);
        Exigir(archivo is not null && archivo.Ubicacion.StartsWith("json:", StringComparison.Ordinal)
            && JsonOperacion.Hash(archivo.Ubicacion[5..]) == archivo.HashContenido,
            "El archivo de contexto no pertenece a esta ejecucion o no supera la verificacion de integridad.");
        var politica = await Politica(conversacion.PoliticaOrquestacionId, ct);
        var capacidad = await CapacidadContexto(ejecucion.AgenteId, politica, ct);
        Exigir(paso.EntradaPersistida is not null, "Falta la entrada persistida de este ciclo.");
        var resultado = lecturaContexto.Leer(archivo!.Ubicacion[5..], archivo.HashContenido!,
            paso.EntradaPersistida!, Protocolo, consulta, capacidad.Limite, capacidad.Configuraciones);
        var anterior = await db.Set<Mensaje>().AsNoTracking()
            .Where(x => x.EjecucionId == paso.EjecucionId && x.ClaveOperacion != null
                && x.ClaveOperacion.StartsWith("observacion-runtime:"))
            .OrderByDescending(x => x.Secuencia).FirstOrDefaultAsync(ct);
        Exigir(anterior?.Tipo != "RESULTADO_CONTEXTO" || !MismaPaginaContexto(anterior.Contenido, resultado),
            "Esta pagina ya fue recibida. Usa su contenido o continua desde la posicion hasta.");
        await ObservarAsync(paso, "RESULTADO_CONTEXTO", resultado, null, ct);
    }

    private static bool MismaPaginaContexto(string anterior, string actual)
    {
        using var previa = JsonDocument.Parse(anterior);
        using var nueva = JsonDocument.Parse(actual);
        return previa.RootElement.GetProperty("archivoId").GetGuid()
                == nueva.RootElement.GetProperty("archivoId").GetGuid()
            && previa.RootElement.GetProperty("desde").GetInt32()
                == nueva.RootElement.GetProperty("desde").GetInt32()
            && previa.RootElement.GetProperty("hasta").GetInt32()
                == nueva.RootElement.GetProperty("hasta").GetInt32();
    }
}
