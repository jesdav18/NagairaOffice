using System.Text;
using System.Text.Json;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Application;

public sealed class DescubrimientoAppService(IDescubrimientoRepository repository,
    IAccesoCatalogo acceso, ClienteMcp mcp)
{
    public async Task<IReadOnlyList<OperacionDescubierta>> DescubrirAsync(Guid oficina, Guid conexion, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        var entidad = await repository.ObtenerAsync(oficina, conexion, ct);
        ReglasRegistro.Requerir(entidad.TipoAdaptador == "MCP_HTTP", "Selecciona una conexion MCP_HTTP.");
        var configuracion = ConfiguracionExterna.Leer(entidad.Configuracion);
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromSeconds(configuracion.TimeoutSegundos));
        try
        {
            var sesion = await mcp.AbrirAsync(oficina, entidad.CredencialId, configuracion, null, limite.Token);
            var herramientas = await ListarAsync(sesion, configuracion, limite.Token);
            await repository.RegistrarAsync(oficina, conexion, entidad.Revision, true, ct);
            return herramientas;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            await repository.RegistrarAsync(oficina, conexion, entidad.Revision, false, ct);
            throw new DomainValidationException("No se pudo descubrir MCP. Revisa destino, credencial, protocolo y esquemas compatibles.");
        }
    }

    public async Task<IReadOnlyList<OperacionDescubierta>> ImportarAsync(Guid oficina, Guid conexion, string documento, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        var entidad = await repository.ObtenerAsync(oficina, conexion, ct);
        ReglasRegistro.Requerir(entidad.TipoAdaptador == "REST", "Selecciona una conexion REST.");
        var config = ConfiguracionExterna.Leer(entidad.Configuracion);
        ReglasRegistro.Requerir(Encoding.UTF8.GetByteCount(documento) <= config.MaxRespuestaBytes, "El documento excede el limite de la conexion.");
        var contratos = ImportadorOpenApi.Importar(documento, config.MaxRespuestaBytes);
        return contratos.Select(x => new OperacionDescubierta(x.Codigo, x.Nombre, x.Descripcion,
            x.EsquemaEntrada, x.EsquemaSalida, x.ConfiguracionOperacion)).ToArray();
    }

    private static async Task<IReadOnlyList<OperacionDescubierta>> ListarAsync(SesionMcp sesion,
        ConfiguracionExterna config, CancellationToken ct)
    {
        var resultados = new List<OperacionDescubierta>();
        var cursores = new HashSet<string>();
        string? cursor = null;
        long total = 0;
        for (var pagina = 0; pagina < config.MaxPaginas; pagina++)
        {
            var respuesta = await sesion.LlamarAsync("tools/list", cursor is null ? new { } : (object)new { cursor }, ct);
            total += Encoding.UTF8.GetByteCount(respuesta.GetRawText());
            ReglasRegistro.Requerir(total <= config.MaxRespuestaBytes, "El catalogo excede el limite configurado.");
            foreach (var herramienta in respuesta.GetProperty("tools").EnumerateArray())
            {
                resultados.Add(Convertir(herramienta));
            }
            ReglasRegistro.Requerir(resultados.Select(x => x.Codigo).Distinct().Count() == resultados.Count, "Catalogo MCP con nombres repetidos.");
            cursor = respuesta.TryGetProperty("nextCursor", out var siguiente) ? siguiente.GetString() : null;
            if (string.IsNullOrEmpty(cursor)) return resultados;
            ReglasRegistro.Requerir(cursores.Add(cursor), "El servidor repitio el cursor MCP.");
        }
        throw new DomainValidationException("El catalogo excede el limite de paginas.");
    }
    private static OperacionDescubierta Convertir(JsonElement herramienta)
    {
        var nombre = herramienta.GetProperty("name").GetString()!;
        var entrada = herramienta.GetProperty("inputSchema").GetRawText();
        var descripcion = herramienta.TryGetProperty("description", out var desc) ? desc.GetString()! : nombre;
        try
        {
            EsquemaHerramienta.ValidarDefinicion(entrada);
            using var schema = JsonDocument.Parse(entrada);
            var argumentos = schema.RootElement.TryGetProperty("properties", out var props)
                ? props.EnumerateObject().ToDictionary(x => x.Name, x => new VinculoExterno("PARAMETRO", x.Name, null, null))
                : new Dictionary<string, VinculoExterno>();
            var op = new OperacionExterna(null, null, nombre, argumentos, null, null, null, null, 0, "", entrada);
            var salida = "{\"type\":\"object\"}";
            if (herramienta.TryGetProperty("outputSchema", out var schemaSalida))
            {
                EsquemaHerramienta.ValidarDefinicion(schemaSalida.GetRawText());
                salida = JsonSerializer.Serialize(new { type = "object", properties = new { structuredContent = schemaSalida }, required = new[] { "structuredContent" } });
            }
            return new(nombre, nombre, descripcion, entrada, salida, JsonSerializer.Serialize(op, ConfiguracionExterna.Json));
        }
        catch (DomainValidationException)
        {
            return new(nombre, nombre, descripcion, entrada, "{}", "{}", "Contrato JSON Schema no compatible; no se puede habilitar esta operacion.");
        }
    }

}
