using System.Text.Json;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Application;

public sealed class McpAdaptador(ClienteMcp cliente) : IAdaptadorHerramienta
{
    public string Codigo => "MCP_HTTP";

    public CotizacionHerramienta Validar(ContextoHerramienta contexto, string moneda)
    {
        var preparada = PreparadorOperacion.Preparar(contexto, moneda);
        ReglasRegistro.Texto(preparada.Operacion.HerramientaRemota, "Herramienta MCP");
        ReglasRegistro.Texto(preparada.Operacion.EsquemaRemoto, "Esquema MCP aprobado");
        ReglasRegistro.Requerir(contexto.Accion.ModoIdempotencia == "SIN_GARANTIA", "MCP no garantiza idempotencia de escrituras.");
        EsquemaHerramienta.Validar(preparada.Operacion.EsquemaRemoto!, preparada.Argumentos.ToJsonString());
        return new(preparada.Operacion.CostoMaximo, preparada.Operacion.Moneda);
    }

    public async Task<ResultadoHerramienta> EjecutarAsync(ContextoHerramienta contexto, string claveIdempotencia, CancellationToken ct)
    {
        var op = JsonSerializer.Deserialize<OperacionExterna>(contexto.Accion.ConfiguracionOperacion, ConfiguracionExterna.Json)!;
        Validar(contexto, op.Moneda);
        var preparada = PreparadorOperacion.Preparar(contexto, op.Moneda);
        var sesion = await cliente.AbrirAsync(contexto.OficinaId, preparada.CredencialId, preparada.Conexion, preparada.VersionCredencial, ct);
        var respuesta = await sesion.LlamarAsync("tools/call", new { name = op.HerramientaRemota, arguments = preparada.Argumentos }, ct);
        if (respuesta.TryGetProperty("isError", out var error) && error.GetBoolean())
            return new(respuesta.GetRawText(), op.CostoMaximo,
                Resultado: contexto.Accion.ClaseEfecto == "LECTURA" ? ResultadoFuncional.FalloRecuperable : ResultadoFuncional.Incierto,
                ErrorCodigo: "MCP_TOOL_ERROR", Motivo: "La herramienta MCP informo un error; ver el resultado original.");
        var datos = PreparadorOperacion.Puntero(respuesta, op.PunteroResultado);
        return new(datos.GetRawText(), op.CostoMaximo, PreparadorOperacion.Identificador(respuesta, op.PunteroIdentificador));
    }
}
