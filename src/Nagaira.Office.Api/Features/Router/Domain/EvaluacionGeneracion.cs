namespace Nagaira.Office.Features.Router.Domain;

public enum EstadoGeneracion
{
    Incierto,
    Completa,
    FalloRecuperable,
    FalloDefinitivo
}

public sealed record ResultadoGeneracion(EstadoGeneracion Estado, string? Codigo, string? Detalle)
{
    public bool LimiteSalidaAlcanzado { get; init; }
    public bool RequiereModeloAlternativo { get; init; }
    public bool RequiereCredencialAlternativa { get; init; }
}

public static class EvaluacionGeneracion
{
    public static ResultadoGeneracion Evaluar(RespuestaProveedor? respuesta, FalloProveedor? fallo, string? codigo)
    {
        if (respuesta is not null)
        {
            if (!respuesta.Finalizada)
            {
                return new(EstadoGeneracion.Incierto, codigo ?? "GENERACION_NO_CONFIRMADA", respuesta.MotivoFinalizacion);
            }
            if (respuesta.Completa && !string.IsNullOrWhiteSpace(respuesta.Texto))
            {
                return new(EstadoGeneracion.Completa, null, null);
            }
            return new(respuesta.FalloRecuperable ? EstadoGeneracion.FalloRecuperable : EstadoGeneracion.FalloDefinitivo,
                codigo ?? "GENERACION_NO_COMPLETADA", respuesta.MotivoFinalizacion
                    ?? "El proveedor finalizo la llamada sin una respuesta utilizable; no informo el motivo.")
            {
                RequiereModeloAlternativo = respuesta.LimiteSalidaAlcanzado,
                LimiteSalidaAlcanzado = respuesta.LimiteSalidaAlcanzado
            };
        }
        return new(fallo?.RechazoConfirmado == true
                ? fallo.ReintentableSeguro ? EstadoGeneracion.FalloRecuperable : EstadoGeneracion.FalloDefinitivo
                : EstadoGeneracion.Incierto,
            codigo ?? "RESPUESTA_NO_CONFIRMADA", fallo?.Detalle)
        {
            RequiereModeloAlternativo = fallo?.RequiereModeloAlternativo == true,
            RequiereCredencialAlternativa = fallo?.RequiereCredencialAlternativa == true
        };
    }
}
