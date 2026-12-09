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
    IOptions<RouterOptions> options, IReintentosRouter? reintentos = null) : IRouterAppService
{
    private readonly IReintentosRouter politicaReintentos = reintentos ?? new ReintentosRouter();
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
            return Restaurar(anterior);
        }

        var modelos = seleccion.Ordenar(solicitud, contexto, politica, _options.MonedaComparacion);
        var historial = contexto.Intentos.ToList();
        var primerIntento = (anterior?.Numero ?? 0) + 1;
        for (var intento = primerIntento; intento <= politica.IntentosMaximos; intento++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var modelo = politicaReintentos.Seleccionar(politica, modelos, historial);
            if (modelo is null)
            {
                return Restaurar(historial.OrderByDescending(x => x.Numero).First());
            }

            var resultado = await ejecutor.EjecutarAsync(solicitud, politica, modelo, intento, cancellationToken);
            historial.Add(new(resultado.LlamadaId, modelo.Id, intento, resultado.Respuesta?.Texto,
                resultado.ResultadoGeneracion!, resultado.ReintentableSeguro, modelo.Credencial.Id));
            if (resultado.ResultadoGeneracion?.Estado == EstadoGeneracion.Completa
                || !resultado.ReintentableSeguro || intento == politica.IntentosMaximos)
            {
                return new ResultadoRouter(resultado.ResultadoGeneracion?.Estado == EstadoGeneracion.Completa,
                    resultado.LlamadaId, modelo.Id, resultado.Respuesta?.Texto, resultado.Error, intento)
                {
                    ResultadoGeneracion = resultado.ResultadoGeneracion,
                    RechazoConfirmado = resultado.RechazoConfirmado,
                    ErrorDetalle = resultado.ErrorDetalle
                };
            }

            await Task.Delay(_options.EsperaReintentoMilisegundos, cancellationToken);
        }

        throw new DomainValidationException("La politica no permite intentos.");
    }

    private static ResultadoRouter Restaurar(IntentoPersistido intento)
    {
        return new ResultadoRouter(intento.Resultado.Estado == EstadoGeneracion.Completa,
            intento.LlamadaId, intento.ModeloId, intento.Texto, intento.Resultado.Codigo, intento.Numero)
        {
            ResultadoGeneracion = intento.Resultado,
            RechazoConfirmado = intento.Resultado.Estado == EstadoGeneracion.FalloDefinitivo,
            ErrorDetalle = intento.Resultado.Detalle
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
