using System.Text.Json;
using System.Text.Json.Serialization;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Modelos.Domain;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfiguracionRuntimeModelo(
    string Codificacion = "o200k_base",
    decimal FactorEstimacionEntrada = 1,
    long TokensAdicionalesEntrada = 0,
    decimal? MultiplicadorCacheLectura = null,
    decimal? MultiplicadorCacheEscritura = null,
    long? MaxEntradaTarifa = null,
    string? ReferenciaTarifa = null,
    ConfiguracionGeneracionAdaptativa? GeneracionAdaptativa = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ConfiguracionRuntimeModelo? Leer(string? json)
    {
        if (json is null)
        {
            return null;
        }

        try
        {
            var configuracion = JsonSerializer.Deserialize<ConfiguracionRuntimeModelo>(json, Json);
            ReglasRegistro.Requerir(configuracion is not null, "ConfiguracionRuntime debe ser un objeto.");
            configuracion!.Validar();
            return configuracion;
        }
        catch (JsonException)
        {
            throw new DomainValidationException("ConfiguracionRuntime contiene un contrato JSON invalido.");
        }
    }

    public void Validar()
    {
        GeneracionAdaptativa?.Validar();
        ReglasRegistro.Requerir(Codificacion is "o200k_base" or "cl100k_base",
            "La codificacion debe ser o200k_base o cl100k_base.");
        ReglasRegistro.Requerir(FactorEstimacionEntrada >= 1,
            "El factor de estimacion no puede reducir el conteo de tokens.");
        ReglasRegistro.Requerir(TokensAdicionalesEntrada >= 0,
            "Los tokens adicionales de entrada no pueden ser negativos.");
        ReglasRegistro.Requerir(MultiplicadorCacheLectura is null or >= 0
            && MultiplicadorCacheEscritura is null or >= 0,
            "Los multiplicadores de cache no pueden ser negativos.");
        ReglasRegistro.Requerir(MaxEntradaTarifa is null or > 0,
            "El alcance de la tarifa debe ser positivo.");
        ReglasRegistro.Requerir(ReferenciaTarifa is null || !string.IsNullOrWhiteSpace(ReferenciaTarifa),
            "La referencia de tarifa no puede estar vacia.");
    }

    public string Serializar()
    {
        Validar();
        return JsonSerializer.Serialize(this, Json);
    }
}
