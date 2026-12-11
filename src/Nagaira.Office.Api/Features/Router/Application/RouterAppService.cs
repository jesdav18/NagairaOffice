using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Router.Application;

public sealed class RouterAppService(
    IRouterRepository repository,
    SeleccionModelo seleccion,
    EjecutorIntento ejecutor,
    IEnumerable<IProveedorIa> proveedores,
    IAlmacenSecretos secretos,
    IOptions<RouterOptions> options, IReintentosRouter? reintentos = null,
    IPlanificadorGeneracion? generacion = null) : IRouterAppService
{
    private readonly IPlanificadorGeneracion planificador = generacion
        ?? new PlanificadorGeneracion(reintentos ?? new ReintentosRouter());
    private readonly RouterOptions _options = options.Value;

    public Task<ResultadoRouter> EjecutarAsync(EjecutarRouterDto solicitud, CancellationToken cancellationToken)
    {
        var peticion = new SolicitudRouter(solicitud.OficinaId, solicitud.EjecucionId, solicitud.Texto,
            solicitud.MaxTokensSalida, solicitud.Capacidades, solicitud.Credenciales);
        return EjecutarAsync(peticion, cancellationToken);
    }

    public async Task<ResultadoRouter> EjecutarAsync(SolicitudRouter solicitud, CancellationToken cancellationToken)
    {
        var contexto = await repository.CargarAsync(solicitud, cancellationToken);
        solicitud = solicitud with { Instrucciones = solicitud.Instrucciones ?? contexto.Instrucciones };
        var politica = seleccion.ResolverPolitica(contexto);
        if (solicitud.LimiteIntentos is { } limite) {
            if (limite < 1) throw new DomainValidationException("Limite de intentos invalido.");
            politica = politica with { IntentosMaximos = Math.Min(politica.IntentosMaximos, limite) };
        }
        var anterior = contexto.Intentos.OrderByDescending(x => x.Numero).FirstOrDefault();
        if (anterior is not null && (!anterior.ReintentableSeguro
            || anterior.Numero >= politica.IntentosMaximos))
        {
            return Restaurar(anterior, anterior.ReintentableSeguro && anterior.Numero >= politica.IntentosMaximos
                ? "Se agotaron los intentos autorizados por la politica." : null);
        }

        var modelos = seleccion.Ordenar(solicitud, contexto, politica, _options.MonedaComparacion);
        var historial = contexto.Intentos.ToList();
        var primerIntento = (anterior?.Numero ?? 0) + 1;
        for (var intento = primerIntento; intento <= politica.IntentosMaximos; intento++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var plan = planificador.Planificar(solicitud, politica, modelos, historial);
            if (plan is null)
            {
                var ultimo = historial.OrderByDescending(x => x.Numero).FirstOrDefault();
                if (ultimo is null)
                {
                    throw new DomainValidationException("No hay una generacion compatible con los limites autorizados.");
                }
                return Restaurar(ultimo, "No queda una adaptacion autorizada ni un modelo alternativo permitido por la politica.");
            }

            if (intento > primerIntento)
            {
                try
                {
                    await Task.Delay(_options.EsperaReintentoMilisegundos, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return Restaurar(historial.OrderByDescending(x => x.Numero).First(),
                        "El procesamiento se interrumpio antes de enviar el siguiente intento.");
                }
            }
            var resultado = await ejecutor.EjecutarAsync(plan.Solicitud, politica, plan.Modelo, intento, cancellationToken);
            var confirmado = new IntentoPersistido(resultado.LlamadaId, plan.Modelo.Id, intento, resultado.Respuesta?.Texto,
                resultado.ResultadoGeneracion!, resultado.ReintentableSeguro, plan.Modelo.Credencial.Id)
            {
                MaxTokensSalida = plan.Solicitud.MaxTokensSalida,
                Adaptacion = plan.Solicitud.Adaptacion
            };
            historial.Add(confirmado);
            if (resultado.ResultadoGeneracion?.Estado == EstadoGeneracion.Completa
                || !resultado.ReintentableSeguro || intento == politica.IntentosMaximos)
            {
                return Restaurar(confirmado, resultado.ReintentableSeguro && intento == politica.IntentosMaximos
                    ? "Se agotaron los intentos autorizados por la politica." : null) with
                {
                    RechazoConfirmado = resultado.RechazoConfirmado
                };
            }
        }

        throw new DomainValidationException("La politica no permite intentos.");
    }

    private static ResultadoRouter Restaurar(IntentoPersistido intento, string? motivoDetencion = null)
    {
        var resultado = motivoDetencion is null ? intento.Resultado : intento.Resultado with
        {
            Detalle = string.Join(" ", new[] { intento.Resultado.Detalle, motivoDetencion }
                .Where(valor => !string.IsNullOrWhiteSpace(valor)))
        };
        return new ResultadoRouter(intento.Resultado.Estado == EstadoGeneracion.Completa,
            intento.LlamadaId, intento.ModeloId, intento.Texto, intento.Resultado.Codigo, intento.Numero)
        {
            ResultadoGeneracion = resultado,
            RechazoConfirmado = intento.Resultado.Estado == EstadoGeneracion.FalloDefinitivo,
            ErrorDetalle = resultado.Detalle
        };
    }

    public async Task<int> SincronizarAsync(SincronizarModelosDto solicitud, CancellationToken cancellationToken)
    {
        var conexion = await repository.ObtenerConexionAsync(solicitud.OficinaId, solicitud.CredencialId, cancellationToken);
        var proveedor = proveedores.SingleOrDefault(item => item.Codigo == conexion.Codigo)
            ?? throw new DomainValidationException("Proveedor sin adaptador registrado.");
        var secreto = await secretos.ResolverAsync(conexion.Credencial, solicitud.OficinaId, cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSegundos));
        var modelos = await proveedor.DescubrirAsync(conexion, secreto, timeout.Token);
        return await repository.SincronizarAsync(conexion, modelos, cancellationToken);
    }
}
