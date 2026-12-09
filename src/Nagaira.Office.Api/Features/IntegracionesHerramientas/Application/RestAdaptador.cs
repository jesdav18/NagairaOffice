using System.Text.Json;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using System.Text.Json.Nodes;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Application;

public sealed class RestAdaptador(ITransporteExterno transporte) : IAdaptadorHerramienta
{
    public string Codigo => "REST";

    public CotizacionHerramienta Validar(ContextoHerramienta contexto, string moneda)
    {
        var preparada = PreparadorOperacion.Preparar(contexto, moneda);
        var op = preparada.Operacion;
        PreparadorOperacion.DestinoRest(preparada);
        ReglasRegistro.Requerir(op.Metodo == "GET" || contexto.Accion.ClaseEfecto != "LECTURA", "Una escritura HTTP no puede declararse lectura.");
        ReglasRegistro.Requerir(op.Metodo != "GET" || (op.Cuerpo ?? []).Length == 0, "GET no admite cuerpo.");
        ReglasRegistro.Requerir((op.Consulta ?? []).Concat(op.Cuerpo ?? []).All(op.Argumentos.ContainsKey), "Vinculacion REST incompleta.");
        ReglasRegistro.Requerir(contexto.Accion.ModoIdempotencia == "SIN_GARANTIA"
            || contexto.Accion.ModoIdempotencia == "CLAVE_EXTERNA" && op.CabeceraIdempotencia is not null,
            "REST requiere garantia externa explicita o SIN_GARANTIA.");
        var utilizados = (op.Consulta ?? []).Concat(op.Cuerpo ?? []).Concat(
            System.Text.RegularExpressions.Regex.Matches(op.Ruta!, "\\{([^{}]+)\\}").Select(x => x.Groups[1].Value)).ToHashSet(StringComparer.Ordinal);
        ReglasRegistro.Requerir(op.Argumentos.Keys.All(utilizados.Contains), "Hay argumentos o recursos sin uso en la peticion REST.");
        if (op.CabeceraIdempotencia is not null) RedExterna.Cabecera(op.CabeceraIdempotencia);
        return new(op.CostoMaximo, op.Moneda);
    }

    public async Task<ResultadoHerramienta> EjecutarAsync(ContextoHerramienta contexto, string claveIdempotencia, CancellationToken ct)
    {
        var op = JsonSerializer.Deserialize<OperacionExterna>(contexto.Accion.ConfiguracionOperacion, ConfiguracionExterna.Json)!;
        Validar(contexto, op.Moneda);
        var preparada = PreparadorOperacion.Preparar(contexto, op.Moneda);
        var cabeceras = new Dictionary<string, string> { ["Accept"] = "application/json" };
        if (op.CabeceraIdempotencia is not null) cabeceras.Add(op.CabeceraIdempotencia, claveIdempotencia);
        var cuerpo = new JsonObject();
        foreach (var nombre in (op.Cuerpo ?? []).Where(preparada.Argumentos.ContainsKey)) cuerpo[nombre] = preparada.Argumentos[nombre]?.DeepClone();
        var respuesta = await transporte.EnviarAsync(new(contexto.OficinaId, preparada.CredencialId,
            preparada.Conexion, PreparadorOperacion.DestinoRest(preparada), op.Metodo!,
            (op.Cuerpo ?? []).Length == 0 ? null : cuerpo.ToJsonString(), cabeceras,
            Math.Min(contexto.Accion.MaxResultadoBytes, preparada.Conexion.MaxRespuestaBytes),
            VersionCredencial: preparada.VersionCredencial), ct);
        if (respuesta.Estado is < 200 or >= 300)
        {
            var resultado = respuesta.Estado switch
            {
                401 or 403 or 405 or 410 => ResultadoFuncional.FalloDefinitivo,
                400 or 404 or 409 or 422 or 429 => ResultadoFuncional.FalloRecuperable,
                _ => ResultadoFuncional.Incierto
            };
            return new(JsonSerializer.Serialize(new { estadoHttp = respuesta.Estado, error = respuesta.Contenido }),
                op.CostoMaximo, Resultado: resultado, ErrorCodigo: "HTTP_" + respuesta.Estado,
                Motivo: $"El servicio devolvio HTTP {respuesta.Estado}.");
        }
        var valor = JsonSerializer.Deserialize<JsonElement>(string.IsNullOrWhiteSpace(respuesta.Contenido) ? "null" : respuesta.Contenido);
        var datos = PreparadorOperacion.Puntero(valor, op.PunteroResultado);
        return new(JsonSerializer.Serialize(new { estadoHttp = respuesta.Estado, datos }), op.CostoMaximo, PreparadorOperacion.Identificador(valor, op.PunteroIdentificador));
    }
}
