namespace Nagaira.Office.Features.Router.Application;

public sealed class RouterOptions
{
    public string MonedaComparacion { get; set; } = string.Empty;

    public int TimeoutSegundos { get; set; }

    public int AuditoriaTimeoutSegundos { get; set; }

    public int EsperaReintentoMilisegundos { get; set; }

    public int MaxRespuestaBytes { get; set; }

    public int MaxPaginasCatalogo { get; set; }

    public string PrefijoSecretos { get; set; } = string.Empty;

    public Dictionary<string, ProveedorOptions> Proveedores { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class ProveedorOptions
{
    public Dictionary<string, ModeloProveedorOptions> Modelos { get; set; } = new(StringComparer.Ordinal);

    public string UrlBase { get; set; } = string.Empty;

    public string RutaGeneracion { get; set; } = string.Empty;

    public string RutaModelos { get; set; } = string.Empty;

    public string? VersionApi { get; set; }
}

public sealed class ModeloProveedorOptions
{
    public bool AdmiteObjetoJson { get; set; }
    public decimal? MultiplicadorCacheLectura { get; set; }
    public decimal? MultiplicadorCacheEscritura { get; set; }
    public long? MaxEntradaTarifa { get; set; }
}
