using System.Text.Json;

namespace Nagaira.Office.Features.Router.Domain;

public sealed record EvidenciaGeneracion(string? Texto, ResultadoGeneracion Resultado,
    bool ReintentableSeguro)
{
    public static EvidenciaGeneracion Leer(string contenido, string estado, string? error)
    {
        using var documento = JsonDocument.Parse(contenido);
        var raiz = documento.RootElement;
        var texto = raiz.TryGetProperty("texto", out var valorTexto)
            && valorTexto.ValueKind == JsonValueKind.String ? valorTexto.GetString() : null;
        var resultado = raiz.TryGetProperty("resultadoGeneracion", out var valorResultado)
            && valorResultado.ValueKind == JsonValueKind.Object
                ? valorResultado.Deserialize<ResultadoGeneracion>() : null;
        resultado ??= estado == "COMPLETADA" && !string.IsNullOrWhiteSpace(texto)
            ? new(EstadoGeneracion.Completa, null, null)
            : new(EstadoGeneracion.Incierto, error ?? "GENERACION_NO_CONFIRMADA",
                "La evidencia historica no permite confirmar el resultado del intento.");
        if (resultado.Estado == EstadoGeneracion.Completa && string.IsNullOrWhiteSpace(texto))
        {
            resultado = new(EstadoGeneracion.FalloDefinitivo, "RESPUESTA_CONFIRMADA_VACIA",
                "La llamada finalizo pero su evidencia no contiene una decision utilizable.");
        }

        if (resultado.Codigo == "GENERACION_NO_COMPLETADA" && resultado.RequiereModeloAlternativo)
        {
            resultado = resultado with { LimiteSalidaAlcanzado = true };
        }

        var reintentable = resultado.Estado == EstadoGeneracion.FalloRecuperable
            && raiz.TryGetProperty("reintentableSeguro", out var seguro)
            && seguro.ValueKind == JsonValueKind.True;
        return new(texto, resultado, reintentable);
    }
}
