using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Application;

public sealed record ResultadoIntento(Guid LlamadaId, RespuestaProveedor? Respuesta, string? Error, bool ReintentableSeguro);

public sealed class EjecutorIntento(
    IRouterRepository repository,
    IAlmacenSecretos secretos,
    IEnumerable<IProveedorIa> proveedores,
    SeleccionModelo seleccion,
    IOptions<RouterOptions> options)
{
    public async Task<ResultadoIntento> EjecutarAsync(
        SolicitudRouter solicitud,
        PoliticaRouter politica,
        CandidatoModelo modelo,
        int intento,
        CancellationToken cancellationToken)
    {
        var id = await repository.IniciarAsync(solicitud, politica, modelo, intento, cancellationToken);
        RespuestaProveedor? respuesta = null;
        string? error = null;
        var estado = "COMPLETADA";
        var reintentar = false;
        try
        {
            respuesta = await EnviarAsync(solicitud, modelo, cancellationToken);
            if (!respuesta.Completa)
            {
                estado = "INCOMPLETA";
                error = "GENERACION_NO_COMPLETADA";
            }
        }
        catch (OperationCanceledException)
        {
            estado = cancellationToken.IsCancellationRequested ? "CANCELADA" : "TIMEOUT";
            error = estado;
        }
        catch (FalloProveedor fallo)
        {
            estado = "FALLIDA";
            error = fallo.Codigo;
            reintentar = fallo.ReintentableSeguro;
        }
        catch (Exception)
        {
            estado = "FALLIDA";
            error = "ERROR_ADAPTADOR";
        }
        var consumo = respuesta is null ? new ConsumoRouter(null, null, null) : seleccion.CalcularConsumo(modelo, respuesta);
        using var auditoria = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.AuditoriaTimeoutSegundos));
        await repository.FinalizarAsync(id, estado, error, consumo, auditoria.Token);
        cancellationToken.ThrowIfCancellationRequested();
        return new ResultadoIntento(id, respuesta, error, reintentar);
    }

    private async Task<RespuestaProveedor> EnviarAsync(SolicitudRouter solicitud, CandidatoModelo modelo, CancellationToken cancellationToken)
    {
        var proveedor = proveedores.SingleOrDefault(item => item.Codigo == modelo.ProveedorCodigo)
            ?? throw new FalloProveedor("ADAPTADOR_NO_CONFIGURADO");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSegundos));
        var secreto = await secretos.ResolverAsync(modelo.Credencial, solicitud.OficinaId, timeout.Token);
        var conexion = new ConexionProveedor(modelo.ProveedorCodigo, modelo.UrlBase, modelo.Credencial);
        var peticion = new PeticionProveedor(modelo.Identificador, solicitud.Texto, solicitud.MaxTokensSalida, solicitud.Instrucciones, solicitud.Mensajes);
        return await proveedor.EnviarAsync(conexion, secreto, peticion, timeout.Token);
    }
}
