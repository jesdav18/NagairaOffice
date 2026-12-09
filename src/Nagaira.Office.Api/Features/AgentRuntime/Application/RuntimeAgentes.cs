using System.Text.Json;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.AgentRuntime.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentRuntime.Application;

public sealed class RuntimeAgentes(IRouterAppService router, MotorHerramientas herramientas)
{
    public async Task EjecutarAsync(IRuntimeRepository repository, Guid ejecucion, Guid token, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var paso = await repository.CargarPasoAsync(ejecucion, token, herramientas.Adaptadores, ct);
            if (paso is null) return;
            if (paso.Respuesta is null && !await ConsultarAsync(repository, paso, ct)) return;
            paso = await repository.CargarPasoAsync(ejecucion, token, herramientas.Adaptadores, ct);
            if (paso is null || !await DecidirAsync(repository, paso, ct)) return;
        }
    }

    private async Task<bool> ConsultarAsync(IRuntimeRepository repository, PasoRuntime paso, CancellationToken ct)
    {
        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        plazo.CancelAfter(TimeSpan.FromSeconds(paso.SegundosRestantes));
        var resultado = await router.EjecutarAsync(paso.Solicitud!, plazo.Token);
        if (!resultado.Exito || string.IsNullOrWhiteSpace(resultado.Texto))
        {
            await repository.BloquearAsync(paso, "El modelo no devolvio una respuesta confirmada. Causa: "
                + (resultado.ErrorCodigo ?? "RESPUESTA_VACIA") + (resultado.ErrorDetalle is null ? "" : ". " + resultado.ErrorDetalle),
                !resultado.RechazoConfirmado, CancellationToken.None);
            return false;
        }
        await repository.GuardarRespuestaAsync(paso, resultado.Texto, CancellationToken.None);
        return true;
    }

    private async Task<bool> DecidirAsync(IRuntimeRepository repository, PasoRuntime paso, CancellationToken ct)
    {
        DecisionHerramientaRuntime? decision;
        try
        {
            decision = DecisionRuntime.Leer(paso.Respuesta!, paso.EntradaPersistida);
        }
        catch (DomainValidationException ex)
        {
            return await Corregir(repository, paso, ex.Message, ct);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return await Corregir(repository, paso, "Respuesta invalida: devuelve una accion JSON del protocolo.", ct);
        }
        return decision is null
            ? await AplicarDecisionAsync(repository, paso, ct)
            : await UsarHerramientaAsync(repository, paso, decision, ct);
    }

    private static async Task<bool> AplicarDecisionAsync(IRuntimeRepository repository, PasoRuntime paso, CancellationToken ct)
    {
        try
        {
            await repository.FinalizarAsync(paso, ct);
            return false;
        }
        catch (DomainValidationException ex)
        {
            return await Corregir(repository, paso, ex.Message, ct);
        }
    }

    private async Task<bool> UsarHerramientaAsync(IRuntimeRepository repository, PasoRuntime paso,
        DecisionHerramientaRuntime decision, CancellationToken ct)
    {
        try
        {
            using var plazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            plazo.CancelAfter(TimeSpan.FromSeconds(paso.SegundosRestantes));
            var invocacion = await herramientas.EjecutarAsync(paso.OficinaId,
                new(paso.EjecucionId, decision.AccionId, decision.EntornoId,
                    $"runtime:{paso.EjecucionId}:{paso.Ciclo}", decision.Parametros.GetRawText(), decision.Recursos)
                { TokenProcesamiento = paso.Token }, plazo.Token);
            if (invocacion.Estado == "EN_CURSO")
            {
                await repository.EsperarCapacidadAsync(paso, "La operacion ya esta iniciada; esperando su confirmacion.", ct);
                await Task.Delay(TimeSpan.FromSeconds(Math.Min(1, paso.SegundosRestantes)), ct);
                return true;
            }
            if (invocacion.Estado == "PENDIENTE_APROBACION")
            {
                await repository.EsperarAsync(paso, invocacion.Id, ct);
                return false;
            }
            await repository.ResultadoAsync(paso, invocacion, ct);
            if (invocacion.LeerResultado() == ResultadoFuncional.Incierto)
            {
                var motivo = invocacion.ErrorCodigo switch
                {
                    "HTTP_401" => "El servidor rechazo la autenticación de la herramienta (HTTP 401). Revisa la credencial configurada. No se repetira la operacion.",
                    "HTTP_403" => "El servidor denego el acceso de la herramienta (HTTP 403). Revisa los permisos de la credencial. No se repetira la operacion.",
                    "HTTP_404" => "El servidor no encontro el recurso o no permite verlo con esta credencial (HTTP 404). Revisa el destino y su acceso. No se repetira la operacion.",
                    _ => invocacion.LeerMotivo() ?? invocacion.ErrorCodigo ?? "La herramienta tiene un resultado sin confirmar; no se repetira."
                };
                await repository.BloquearAsync(paso, motivo, true, ct);
                return false;
            }
            if (invocacion.LeerResultado() != ResultadoFuncional.FalloDefinitivo) return true;
            await repository.BloquearAsync(paso, invocacion.LeerMotivo() ?? invocacion.ErrorCodigo
                ?? "La herramienta confirmo un fallo definitivo.", false, ct);
            return false;
        }
        catch (HerramientaOcupadaException ex)
        {
            await repository.EsperarCapacidadAsync(paso, ex.Message, ct);
            // No avanza el ciclo: conserva respuesta, parametros y clave idempotente.
            await Task.Delay(TimeSpan.FromSeconds(Math.Min(1, paso.SegundosRestantes)), ct);
            return true;
        }
        catch (DomainConflictException ex)
        {
            // La herramienta no inicio: el conflicto externo no se corrige consultando al modelo.
            await repository.BloquearAsync(paso, ex.Message, false, ct);
            return false;
        }
        catch (DomainValidationException ex)
        {
            return await Corregir(repository, paso, ex.Message, ct);
        }
    }

    private static async Task<bool> Corregir(IRuntimeRepository repository, PasoRuntime paso, string mensaje, CancellationToken ct)
    {
        if (paso.Correcciones >= paso.MaxCorrecciones)
        {
            await repository.BloquearAsync(paso, $"Se alcanzó el limite de correcciones del agente. Causa: {mensaje}", false, ct);
            return false;
        }
        await repository.ObservarAsync(paso, "ERROR_RUNTIME", mensaje, null, ct);
        return true;
    }
}
