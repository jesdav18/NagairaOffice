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
    private static readonly Lazy<TiktokenTokenizer> Tokenizador = new(
        () => TiktokenTokenizer.CreateForEncoding("o200k_base"));

    public MedicionTokens Medir(SolicitudRouter solicitud)
    {
        var contenido = JsonSerializer.Serialize(new
        {
            instrucciones = solicitud.Instrucciones,
            mensajes = solicitud.Mensajes ?? [new MensajeContexto("user", solicitud.Texto)],
            objetoJson = solicitud.RequiereObjetoJson,
            solicitud.Funciones
        });
        return new(Tokenizador.Value.CountTokens(contenido), "o200k_base", true);
    }
}
