using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Application;

public sealed record ResultadoIntento(Guid LlamadaId, RespuestaProveedor? Respuesta, string? Error, bool ReintentableSeguro)
{
    public ResultadoGeneracion? ResultadoGeneracion { get; init; }
    public bool RechazoConfirmado { get; init; }
    public string? ErrorDetalle { get; init; }
}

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
        var configuracion = options.Value.Proveedores.GetValueOrDefault(modelo.ProveedorCodigo)?.Modelos.GetValueOrDefault(modelo.Identificador);
        modelo = modelo with
        {
            MultiplicadorCacheLectura = configuracion?.MultiplicadorCacheLectura,
            MultiplicadorCacheEscritura = configuracion?.MultiplicadorCacheEscritura,
            MaxEntradaTarifa = configuracion?.MaxEntradaTarifa
        };
        var id = await repository.IniciarAsync(solicitud, politica, modelo, intento, cancellationToken);
        RespuestaProveedor? respuesta = null;
        string? error = null;
        var estado = "COMPLETADA";
        FalloProveedor? rechazo = null;
        var reintentar = false;
        try
        {
            respuesta = await EnviarAsync(solicitud, modelo, cancellationToken);
            if (!respuesta.Completa || !respuesta.Finalizada || string.IsNullOrWhiteSpace(respuesta.Texto))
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
            rechazo = fallo;
            error = fallo.Codigo;
            reintentar = fallo.ReintentableSeguro;
        }
        catch (Exception)
        {
            estado = "FALLIDA";
            error = "ERROR_ADAPTADOR";
        }
        var consumo = respuesta is null ? new ConsumoRouter(null, null, null) : seleccion.CalcularConsumo(modelo, respuesta);
        if (rechazo is not null)
            consumo = new ConsumoRouter(rechazo.RechazoConfirmado ? 0 : null, rechazo.RechazoConfirmado ? 0 : null,
                rechazo.RechazoConfirmado ? 0 : null)
            {
                IdentificadorProveedor = rechazo.IdentificadorProveedor,
                Auditoria = System.Text.Json.JsonSerializer.Serialize(new { rechazo.Codigo, rechazo.Detalle, rechazo.RechazoConfirmado })
            };
        var resultadoGeneracion = EvaluacionGeneracion.Evaluar(respuesta, rechazo, error);
        consumo = consumo with
        {
            TextoRespuesta = resultadoGeneracion.Estado == EstadoGeneracion.Completa ? respuesta!.Texto : null,
            ResultadoGeneracion = resultadoGeneracion
        };
        using var auditoria = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.AuditoriaTimeoutSegundos));
        await repository.FinalizarAsync(id, estado, error, consumo, auditoria.Token);
        cancellationToken.ThrowIfCancellationRequested();
        return new ResultadoIntento(id, respuesta, error, reintentar)
        {
            ResultadoGeneracion = resultadoGeneracion,
            RechazoConfirmado = rechazo?.RechazoConfirmado == true,
            ErrorDetalle = resultadoGeneracion.Detalle
        };
    }

    private async Task<RespuestaProveedor> EnviarAsync(SolicitudRouter solicitud, CandidatoModelo modelo, CancellationToken cancellationToken)
    {
        var proveedor = proveedores.SingleOrDefault(item => item.Codigo == modelo.ProveedorCodigo)
            ?? throw new FalloProveedor("ADAPTADOR_NO_CONFIGURADO");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSegundos));
        var secreto = await secretos.ResolverAsync(modelo.Credencial, solicitud.OficinaId, timeout.Token);
        var conexion = new ConexionProveedor(modelo.ProveedorCodigo, modelo.UrlBase, modelo.Credencial);
        var peticion = new PeticionProveedor(modelo.Identificador, solicitud.Texto, solicitud.MaxTokensSalida, solicitud.Instrucciones, solicitud.Mensajes)
        {
            ObjetoJson = solicitud.RequiereObjetoJson && options.Value.Proveedores.GetValueOrDefault(modelo.ProveedorCodigo)?
                .Modelos.GetValueOrDefault(modelo.Identificador)?.AdmiteObjetoJson == true
        };
        return await proveedor.EnviarAsync(conexion, secreto, peticion, timeout.Token);
    }
}
