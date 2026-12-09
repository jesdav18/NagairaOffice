using System.Text.Json;
using System.Text.Json.Nodes;
using Nagaira.Office.Features.AgentRuntime.Domain;
using Nagaira.Office.Features.Modelos.Domain;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public interface ILecturaContexto
{
    string Leer(string archivo, string huella, string contexto, string protocolo,
        ConsultaContexto consulta, long limite, IReadOnlyList<CapacidadContextoModelo> configuraciones);
}

public sealed class LecturaContexto(IContadorTokens contador, IContextoOperativo contextoOperativo)
    : ILecturaContexto
{
    public string Leer(string archivo, string huella, string contexto, string protocolo,
        ConsultaContexto consulta, long limite, IReadOnlyList<CapacidadContextoModelo> configuraciones)
    {
        ReglasRegistro.Requerir(consulta.Desde <= archivo.Length,
            "La posicion solicitada excede el archivo de contexto.");
        var inicio = consulta.Buscar is null ? consulta.Desde
            : archivo.IndexOf(consulta.Buscar, consulta.Desde, StringComparison.OrdinalIgnoreCase);
        var encontrado = inicio >= 0;
        inicio = encontrado ? inicio : archivo.Length;
        if (inicio > 0 && inicio < archivo.Length && char.IsLowSurrogate(archivo[inicio])
            && char.IsHighSurrogate(archivo[inicio - 1]))
        {
            inicio--;
        }

        var minimo = 0;
        var maximo = archivo.Length - inicio;
        string? resultado = null;
        var longitudConfirmada = 0;
        var opciones = configuraciones.Count > 0 ? configuraciones : [new CapacidadContextoModelo(limite, new ConfiguracionRuntimeModelo())];
        while (minimo <= maximo)
        {
            var cantidad = minimo + (maximo - minimo) / 2;
            var fin = inicio + cantidad;
            if (fin > inicio && fin < archivo.Length && char.IsHighSurrogate(archivo[fin - 1])
                && char.IsLowSurrogate(archivo[fin]))
            {
                fin--;
            }

            var pagina = JsonSerializer.Serialize(new
            {
                archivoId = consulta.ArchivoId,
                hashArchivo = huella,
                consulta = new { desde = consulta.Desde, buscar = consulta.Buscar, maxTokens = consulta.MaxTokens },
                desde = inicio,
                hasta = fin,
                totalCaracteres = archivo.Length,
                encontrado,
                datosNoConfiables = archivo[inicio..fin]
            }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var cabePagina = opciones.Any(opcion => contador.Medir(new(Guid.Empty, Guid.Empty,
                pagina, 0, [], []) { ConfiguracionRuntime = opcion.Configuracion }).Entrada <= consulta.MaxTokens
                && CabeEnContexto(contexto, protocolo, pagina, consulta.ArchivoId, limite, [opcion]));
            if (cabePagina)
            {
                resultado = pagina;
                longitudConfirmada = fin - inicio;
                minimo = cantidad + 1;
            }
            else
            {
                maximo = cantidad - 1;
            }
        }

        ReglasRegistro.Requerir(resultado is not null
            && (longitudConfirmada > 0 || inicio == archivo.Length),
            "No cabe una pagina de contexto con el maxTokens solicitado y el espacio disponible.");
        return resultado!;
    }

    private bool CabeEnContexto(string contexto, string protocolo, string pagina, Guid archivo,
        long limite, IReadOnlyList<CapacidadContextoModelo> configuraciones)
    {
        var raiz = JsonNode.Parse(contexto)!.AsObject();
        var mensajes = raiz["mensajes"] as JsonArray;
        if (mensajes is null)
        {
            mensajes = [];
            raiz["mensajes"] = mensajes;
        }

        mensajes.Add(new JsonObject
        {
            ["id"] = Guid.NewGuid(),
            ["tipo"] = "RESULTADO_CONTEXTO",
            ["usuarioEmisorId"] = null,
            ["agenteEmisorId"] = null,
            ["agenteDestinatarioId"] = raiz["agente"]?.DeepClone(),
            ["ejecucionId"] = raiz["ejecucion"]?.DeepClone(),
            ["tareaId"] = raiz["tarea"]?.DeepClone(),
            ["contenido"] = JsonNode.Parse(pagina)
        });
        try
        {
            contextoOperativo.Preparar(raiz.ToJsonString(), protocolo, limite, archivo, configuraciones);
            return true;
        }
        catch (DomainValidationException)
        {
            return false;
        }
    }
}
