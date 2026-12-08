using System.Text.Json;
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
            await repository.BloquearAsync(paso, "El modelo no devolvio una respuesta confirmada.", true, CancellationToken.None);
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
            decision = DecisionRuntime.Leer(paso.Respuesta!);
        }
        catch (Exception ex) when (ex is JsonException or DomainValidationException or KeyNotFoundException or InvalidOperationException)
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
        catch (DomainValidationException)
        {
            return await Corregir(repository, paso, "La decision no cumple las reglas vigentes de la solicitud.", ct);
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
            if (invocacion.Estado == "PENDIENTE_APROBACION")
            {
                await repository.EsperarAsync(paso, invocacion.Id, ct);
                return false;
            }
            if (invocacion.Estado is "INCIERTA" or "EN_CURSO")
            {
                await repository.BloquearAsync(paso, "La herramienta tiene un resultado sin confirmar; no se repetira.", true, ct);
                return false;
            }
            await repository.ResultadoAsync(paso, invocacion, ct);
            if (invocacion.Estado == "COMPLETADA" || paso.Correcciones < paso.MaxCorrecciones) return true;
            await repository.BloquearAsync(paso, "Se alcanzo el limite de correcciones del agente.", false, ct);
            return false;
        }
        catch (DomainValidationException)
        {
            return await Corregir(repository, paso, "La herramienta no pudo iniciarse. Copia accionId y entornoId exactos de herramientas. Revisa esquemaEntrada y recursosPorRol: los identificadores son UUID, no nombres ni URLs. Los parametros deben coincidir con los recursos y roles declarados. Revisa tambien permisos y limites.", ct);
        }
    }

    private static async Task<bool> Corregir(IRuntimeRepository repository, PasoRuntime paso, string mensaje, CancellationToken ct)
    {
        if (paso.Correcciones >= paso.MaxCorrecciones)
        {
            await repository.BloquearAsync(paso, "Se alcanzo el limite de correcciones del agente.", false, ct);
            return false;
        }
        await repository.ObservarAsync(paso, "ERROR_RUNTIME", mensaje, null, ct);
        return true;
    }
}
