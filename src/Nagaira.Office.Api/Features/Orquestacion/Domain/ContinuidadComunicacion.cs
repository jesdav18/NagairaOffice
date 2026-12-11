using Nagaira.Office.Features.Ejecuciones.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public interface IContinuidadComunicacion
{
    Ejecucion? Origen(Ejecucion ejecucion, IReadOnlyList<Ejecucion> ejecuciones);

    IReadOnlyList<Ejecucion> Antecedentes(Ejecucion ejecucion, IReadOnlyList<Ejecucion> ejecuciones);

    Ejecucion? Destino(Ejecucion ejecucion, Guid agente, EstadoCicloOrquestacion estado);

    bool PuedeRetomar(Ejecucion ejecucion, EstadoCicloOrquestacion estado);

    string ClaveContinuacion(Ejecucion origen, Ejecucion respuesta);
}

public sealed class ContinuidadComunicacion : IContinuidadComunicacion
{
    public Ejecucion? Origen(Ejecucion ejecucion, IReadOnlyList<Ejecucion> ejecuciones)
    {
        var partes = ejecucion.ClaveOperacion?.Split(':');
        if (ejecucion.Tipo != "MENSAJE" || partes is not { Length: >= 2 }
            || partes[0] != "mensaje" || !Guid.TryParse(partes[1], out var id))
        {
            return null;
        }

        return ejecuciones.SingleOrDefault(x => x.Id == id && x.Id != ejecucion.Id
            && x.OficinaId == ejecucion.OficinaId && x.ConversacionId == ejecucion.ConversacionId
            && x.SolicitudId == ejecucion.SolicitudId);
    }

    public IReadOnlyList<Ejecucion> Antecedentes(Ejecucion ejecucion, IReadOnlyList<Ejecucion> ejecuciones)
    {
        var resultado = new List<Ejecucion>();
        var visitadas = new HashSet<Guid> { ejecucion.Id };
        var actual = Origen(ejecucion, ejecuciones);
        while (actual is not null && visitadas.Add(actual.Id))
        {
            resultado.Add(actual);
            actual = Origen(actual, ejecuciones);
        }

        return resultado;
    }

    public Ejecucion? Destino(Ejecucion ejecucion, Guid agente, EstadoCicloOrquestacion estado)
    {
        var antecedentes = Antecedentes(ejecucion, estado.Ejecuciones)
            .Where(x => x.AgenteId == agente).ToArray();
        var trabajo = antecedentes.FirstOrDefault(x => x.Tipo != "MENSAJE");
        var destino = trabajo ?? antecedentes.FirstOrDefault();
        return destino is not null && PuedeRetomar(destino, estado) ? destino : null;
    }

    public bool PuedeRetomar(Ejecucion ejecucion, EstadoCicloOrquestacion estado)
    {
        if (!ejecucion.Activo || ejecucion.Estado is "CANCELADA" or "INCIERTA"
            or "FALLIDA" or "BLOQUEADA")
        {
            return false;
        }

        return ejecucion.Tipo switch
        {
            "TAREA" => estado.Tareas.Any(x => x.Id == ejecucion.TareaId
                && x.AgenteId == ejecucion.AgenteId && x.Estado is "PENDIENTE" or "EN_CURSO"),
            "REVISION" => estado.Aprobaciones.Any(x => x.Id == ReferenciaRevision.Leer(ejecucion.ClaveOperacion)
                && x.AgenteAprobadorId == ejecucion.AgenteId && x.Estado == "PENDIENTE"),
            "COORDINACION" or "MENSAJE" => true,
            _ => false
        };
    }

    public string ClaveContinuacion(Ejecucion origen, Ejecucion respuesta)
    {
        if (origen.Tipo == "REVISION" && ReferenciaRevision.Leer(origen.ClaveOperacion) is Guid revision)
        {
            return $"revisar:{revision}:comunicacion:{respuesta.Id}";
        }

        var partes = origen.ClaveOperacion?.Split(':');
        if (origen.Tipo == "MENSAJE" && partes is { Length: >= 2 } && partes[0] == "mensaje"
            && Guid.TryParse(partes[1], out var emisor))
        {
            return $"mensaje:{emisor}:respuesta:{respuesta.Id}";
        }

        return "comunicacion:" + respuesta.Id;
    }
}
