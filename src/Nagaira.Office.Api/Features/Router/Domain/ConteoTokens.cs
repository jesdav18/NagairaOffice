using System.Text.Json;
using Microsoft.ML.Tokenizers;

namespace Nagaira.Office.Features.Router.Domain;

public sealed record MedicionTokens(long Entrada, string Codificacion, bool Estimada);

public interface IContadorTokens
{
    MedicionTokens Medir(SolicitudRouter solicitud);
}

public sealed class ContadorTokens : IContadorTokens
{
    private static readonly Lazy<TiktokenTokenizer> O200k = new(
        () => TiktokenTokenizer.CreateForEncoding("o200k_base"));
    private static readonly Lazy<TiktokenTokenizer> Cl100k = new(
        () => TiktokenTokenizer.CreateForEncoding("cl100k_base"));

    public MedicionTokens Medir(SolicitudRouter solicitud)
    {
        var contenido = JsonSerializer.Serialize(new
        {
            instrucciones = solicitud.Instrucciones,
            mensajes = solicitud.Mensajes ?? [new MensajeContexto("user", solicitud.Texto)],
            objetoJson = solicitud.RequiereObjetoJson,
            solicitud.Funciones
        });
        var configuracion = solicitud.ConfiguracionRuntime
            ?? new Nagaira.Office.Features.Modelos.Domain.ConfiguracionRuntimeModelo();
        configuracion.Validar();
        var tokenizador = configuracion.Codificacion == "cl100k_base" ? Cl100k.Value : O200k.Value;
        decimal entrada;
        try
        {
            entrada = decimal.Ceiling(tokenizador.CountTokens(contenido)
                * configuracion.FactorEstimacionEntrada + configuracion.TokensAdicionalesEntrada);
        }
        catch (OverflowException)
        {
            throw new Nagaira.Office.Features.Shared.Domain.DomainValidationException(
                "La configuracion de tokenizacion excede el rango admitido.");
        }
        Nagaira.Office.Features.Shared.Domain.ReglasRegistro.Requerir(entrada <= long.MaxValue,
            "La configuracion de tokenizacion excede el rango admitido.");
        return new((long)entrada, configuracion.Codificacion, true);
    }
}
