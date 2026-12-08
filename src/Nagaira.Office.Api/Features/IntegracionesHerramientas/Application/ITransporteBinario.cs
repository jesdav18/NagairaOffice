using Nagaira.Office.Features.IntegracionesHerramientas.Application;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Application;

public sealed record RespuestaBinaria(int Estado, byte[] Contenido, string TipoContenido);

public interface ITransporteBinario
{
    Task<RespuestaBinaria> EnviarAsync(PeticionExterna peticion, byte[]? cuerpo,
        string tipoContenido, string? usuarioToken, CancellationToken ct);
}
