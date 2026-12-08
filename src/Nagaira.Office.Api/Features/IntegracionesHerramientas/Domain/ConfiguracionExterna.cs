using System.Text.Json;
using System.Text.Json.Serialization;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Domain;

public sealed record ConfiguracionExterna(string UrlBase, string Autenticacion, string? CabeceraCredencial,
    int TimeoutSegundos, int MaxRespuestaBytes, int MaxPaginas)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static ConfiguracionExterna Leer(string texto)
    {
        var valor = JsonSerializer.Deserialize<ConfiguracionExterna>(JsonOperacion.Canonico(texto), Json)!;
        ReglasRegistro.Requerir(valor is not null, "Configuracion externa obligatoria.");
        RedExterna.Destino(valor!.UrlBase);
        ReglasRegistro.Requerir(valor.TimeoutSegundos > 0 && valor.MaxRespuestaBytes > 0 && valor.MaxPaginas > 0,
            "Configura timeout, tamano maximo y limite de paginas.");
        ReglasRegistro.Requerir(valor.Autenticacion is "NINGUNA" or "BEARER" or "CABECERA", "Autenticacion no soportada.");
        if (valor.Autenticacion == "CABECERA") RedExterna.Cabecera(valor.CabeceraCredencial);
        return valor;
    }
}

public sealed record VinculoExterno(string Origen, string? Nombre, string? Campo, JsonElement? Valor);
public sealed record OperacionExterna(string? Metodo, string? Ruta, string? HerramientaRemota,
    Dictionary<string, VinculoExterno> Argumentos, string[]? Consulta, string[]? Cuerpo,
    string? PunteroResultado, string? CabeceraIdempotencia, decimal CostoMaximo, string Moneda,
    string? EsquemaRemoto = null, string? PunteroIdentificador = null);
