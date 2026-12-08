using System.Text;
using System.Text.Json;
using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.EjecucionAislada.Application;

public sealed class DockerAdaptador(PlanificadorDocker planificador, IProcesoDocker proceso, IAlmacenEspacios almacen)
    : IAdaptadorHerramienta
{
    public string Codigo => "DOCKER";

    public CotizacionHerramienta Validar(ContextoHerramienta contexto, string moneda)
    {
        var plan = planificador.Preparar(contexto, moneda);
        return new(plan.Operacion.CostoMaximo, moneda);
    }

    public async Task<ResultadoHerramienta> EjecutarAsync(ContextoHerramienta contexto, string claveIdempotencia, CancellationToken ct)
    {
        var operacion = JsonDocker.Leer<OperacionDocker>(contexto.Accion.ConfiguracionOperacion);
        var plan = planificador.Preparar(contexto, operacion.Moneda);
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromSeconds(plan.Entorno.TiempoMaximoSegundos));
        await using var turno = await almacen.BloquearAsync(plan, limite.Token);
        var snapshots = await almacen.LeerAsync(plan, limite.Token);
        var resultado = await proceso.EjecutarAsync(plan, contexto.OficinaId + ":" + claveIdempotencia, snapshots, limite.Token);
        ReglasRegistro.Requerir(Encoding.UTF8.GetByteCount(resultado.Resultado) <= contexto.Accion.MaxResultadoBytes,
            "Resultado Docker demasiado grande.");
        EsquemaHerramienta.Validar(contexto.Accion.EsquemaSalida, resultado.Resultado);
        ReglasConfiguracion.JsonSeguro(resultado.Resultado, "resultado");
        await almacen.GuardarAsync(plan, resultado.Snapshots, limite.Token);
        return new(resultado.Resultado, plan.Operacion.CostoMaximo);
    }
}
