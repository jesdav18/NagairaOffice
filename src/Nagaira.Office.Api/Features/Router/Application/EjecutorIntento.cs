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
        var runtime = modelo.ConfiguracionRuntime
            ?? new Nagaira.Office.Features.Modelos.Domain.ConfiguracionRuntimeModelo(
                MultiplicadorCacheLectura: configuracion?.MultiplicadorCacheLectura,
                MultiplicadorCacheEscritura: configuracion?.MultiplicadorCacheEscritura,
                MaxEntradaTarifa: configuracion?.MaxEntradaTarifa);
        runtime.Validar();
        modelo = modelo with
        {
            OrigenConfiguracionRuntime = modelo.ConfiguracionRuntime is null ? "COMPATIBILIDAD" : "MODELO",
            ConfiguracionRuntime = runtime,
            MultiplicadorCacheLectura = runtime.MultiplicadorCacheLectura,
            MultiplicadorCacheEscritura = runtime.MultiplicadorCacheEscritura,
            MaxEntradaTarifa = runtime.MaxEntradaTarifa
        };
        var proveedor = proveedores.SingleOrDefault(item => item.Codigo == modelo.ProveedorCodigo);
        var funciones = proveedor?.AdmiteFunciones == true && modelo.Capacidades.Contains("LLAMADAS_FUNCIONES")
            ? solicitud.Funciones : [];
        solicitud = solicitud with
        {
            Funciones = funciones,
            ConfiguracionRuntime = runtime,
            RequiereObjetoJson = funciones.Count == 0 && solicitud.RequiereObjetoJson
                && proveedor?.AdmiteObjetoJson == true
                && (modelo.Capacidades.Contains("OBJETO_JSON") || configuracion?.AdmiteObjetoJson == true)
        };
        Guid id;
        try
        {
            id = await repository.IniciarAsync(solicitud, politica, modelo, intento, cancellationToken);
        }
        catch (Nagaira.Office.Features.Shared.Domain.DomainValidationException ex)
            when (solicitud.Adaptacion?.CodigoAnterior is not null)
        {
            throw new Nagaira.Office.Features.Shared.Domain.DomainValidationException(
                $"{ex.Message} Causa original: {solicitud.Adaptacion.CodigoAnterior}. {solicitud.Adaptacion.MotivoAnterior}");
        }
        RespuestaProveedor? respuesta = null;
        string? error = null;
        var estado = "COMPLETADA";
        FalloProveedor? rechazo = null;
        var enviada = false;

        try
        {
            respuesta = await EnviarAsync(solicitud, modelo, () => enviada = true, cancellationToken);
            if (respuesta.FuncionesInvocadas.Count > 0)
            {
                var funcion = respuesta.FuncionesInvocadas.Count == 1
                    ? respuesta.FuncionesInvocadas[0] : null;
                var reconocida = funcion is not null
                    && solicitud.Funciones.Any(x => x.Nombre == funcion.Nombre);
                respuesta = respuesta with
                {
                    Texto = reconocida ? funcion!.Argumentos
                        : System.Text.Json.JsonSerializer.Serialize(new
                        {
                            accion = "decision_nativa_invalida",
                            texto = "Se requiere una unica llamada a una funcion declarada en este ciclo."
                        })
                };
            }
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
            rechazo = enviada ? fallo : new FalloProveedor(fallo.Codigo, fallo.ReintentableSeguro)
            {
                RechazoConfirmado = true,
                RequiereCredencialAlternativa = fallo.RequiereCredencialAlternativa,
                RequiereModeloAlternativo = fallo.RequiereModeloAlternativo,
                Detalle = fallo.Detalle,
                IdentificadorProveedor = fallo.IdentificadorProveedor
            };
            error = fallo.Codigo;
        }
        catch (Exception excepcion)
        {
            estado = "FALLIDA";
            error = "ERROR_ADAPTADOR";
            if (!enviada)
            {
                rechazo = new FalloProveedor("PREPARACION_MODELO_FALLIDA")
                {
                    RechazoConfirmado = true,
                    Detalle = excepcion.GetType().Name
                };
                error = rechazo.Codigo;
            }
        }

        if (!enviada && respuesta is null && rechazo is null)
        {
            rechazo = new FalloProveedor(error ?? "MODELO_NO_ENVIADO")
            {
                RechazoConfirmado = true,
                Detalle = "La solicitud no alcanzo el adaptador del proveedor."
            };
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
        if (resultadoGeneracion.Estado == EstadoGeneracion.FalloRecuperable
            && (!consumo.Entrada.HasValue || !consumo.Salida.HasValue || !consumo.Costo.HasValue))
        {
            resultadoGeneracion = resultadoGeneracion with
            {
                Detalle = resultadoGeneracion.Detalle
                    + " El consumo del intento sigue sin liquidar; requiere conciliacion antes de reintentar."
            };
        }
        consumo = consumo with
        {
            TextoRespuesta = respuesta?.Texto,
            ResultadoGeneracion = resultadoGeneracion,
            ReintentableSeguro = resultadoGeneracion.Estado == EstadoGeneracion.FalloRecuperable
                && (respuesta?.Finalizada == true || rechazo?.RechazoConfirmado == true)
                && consumo.Entrada.HasValue && consumo.Salida.HasValue && consumo.Costo.HasValue
        };
        using var auditoria = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.AuditoriaTimeoutSegundos));
        await repository.FinalizarAsync(id, estado, error, consumo, auditoria.Token);
        cancellationToken.ThrowIfCancellationRequested();
        return new ResultadoIntento(id, respuesta, error, consumo.ReintentableSeguro)
        {
            ResultadoGeneracion = resultadoGeneracion,
            RechazoConfirmado = rechazo?.RechazoConfirmado == true,
            ErrorDetalle = resultadoGeneracion.Detalle
        };
    }

    private async Task<RespuestaProveedor> EnviarAsync(SolicitudRouter solicitud, CandidatoModelo modelo,
        Action confirmarEnvio, CancellationToken cancellationToken)
    {
        var proveedor = proveedores.SingleOrDefault(item => item.Codigo == modelo.ProveedorCodigo)
            ?? throw new FalloProveedor("ADAPTADOR_NO_CONFIGURADO");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSegundos));
        var secreto = await secretos.ResolverAsync(modelo.Credencial, solicitud.OficinaId, timeout.Token);
        var conexion = new ConexionProveedor(modelo.ProveedorCodigo, modelo.UrlBase, modelo.Credencial);
        var peticion = new PeticionProveedor(modelo.Identificador, solicitud.Texto, solicitud.MaxTokensSalida, solicitud.Instrucciones, solicitud.Mensajes)
        {
            ObjetoJson = solicitud.RequiereObjetoJson,
            Funciones = solicitud.Funciones
        };
        timeout.Token.ThrowIfCancellationRequested();
        confirmarEnvio();
        return await proveedor.EnviarAsync(conexion, secreto, peticion, timeout.Token);
    }
}
