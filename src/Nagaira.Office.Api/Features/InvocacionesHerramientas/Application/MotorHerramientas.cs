using System.Text;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Application;

public sealed class MotorHerramientas(IInvocacionHerramientaRepository repository,
    IEnumerable<IAdaptadorHerramienta> adaptadores)
{
    public IReadOnlyCollection<string> Adaptadores => adaptadores.Select(x => x.Codigo).ToArray();

    public async Task<InvocacionHerramienta> EjecutarAsync(Guid oficina, SolicitarHerramienta solicitud, CancellationToken ct)
    {
        await repository.RecuperarAsync(oficina, ct);
        var catalogo = adaptadores.ToDictionary(a => a.Codigo, StringComparer.Ordinal);
        var turno = await repository.PrepararAsync(oficina, solicitud, catalogo, ct);
        if (turno.Token is null || turno.Contexto is null) return turno.Invocacion;
        var contexto = turno.Contexto;
        ResultadoHerramienta? resultado = null;
        string? error = null;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(contexto.Accion.TimeoutSegundos));
            resultado = await catalogo[contexto.Adaptador].EjecutarAsync(contexto,
                turno.Invocacion.ClaveIdempotencia, timeout.Token).WaitAsync(timeout.Token);
            ReglasRegistro.Requerir(Encoding.UTF8.GetByteCount(resultado.Json) <= contexto.Accion.MaxResultadoBytes,
                "El resultado supera el limite configurado.");
            if (resultado.Resultado == ResultadoFuncional.Exito)
                EsquemaHerramienta.Validar(contexto.Accion.EsquemaSalida, resultado.Json);
            ReglasConfiguracion.JsonSeguro(resultado.Json, "resultado");
            ReglasRegistro.Requerir(resultado.Costo >= 0, "Costo invalido.");
        }
        catch (HerramientaNoIniciadaException)
        {
            resultado = null;
            error = "PROCESO_NO_INICIADO";
        }
        catch (HttpRequestException ex) when (ex.StatusCode.HasValue)
        {
            resultado = null;
            error = "HTTP_" + (int)ex.StatusCode.Value;
        }
        catch (Exception)
        {
            resultado = null;
            error = "RESULTADO_NO_CONFIRMADO";
        }
        return await repository.FinalizarAsync(oficina, turno.Invocacion.Id, turno.Token.Value,
            resultado, error, CancellationToken.None);
    }

    public async Task<InvocacionHerramienta> ReintentarAsync(Guid oficina, Guid id, CancellationToken ct)
    {
        await repository.RecuperarAsync(oficina, ct);
        var pedido = await repository.ReintentarAsync(oficina, id,
            adaptadores.ToDictionary(a => a.Codigo, StringComparer.Ordinal), ct);
        return await EjecutarAsync(oficina, pedido, ct);
    }

    public async Task<IReadOnlyList<InvocacionHerramienta>> ListarAsync(Guid oficina, Guid ejecucion, CancellationToken ct)
    {
        return await repository.ListarAsync(oficina, ejecucion, ct);
    }

    public async Task DecidirAsync(Guid oficina, Guid id, Guid usuario, bool aprobar, CancellationToken ct, string? motivo = null)
    {
        await repository.DecidirAsync(oficina, id, usuario, aprobar, ct, motivo);
    }
}
