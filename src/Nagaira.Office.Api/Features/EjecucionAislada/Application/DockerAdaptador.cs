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
    public static ResultadoHerramienta Interpretar(string json, decimal costo)
    {
        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;
        if (!raiz.TryGetProperty("correcto", out var correcto) || correcto.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            return new(json, costo, Resultado: ResultadoFuncional.Incierto, ErrorCodigo: "CONTRATO_RESULTADO_INVALIDO",
                Motivo: "El ejecutor no confirmo el resultado de la operacion.");
        if (!correcto.GetBoolean())
            return new(json, costo, Resultado: ResultadoFuncional.FalloRecuperable, ErrorCodigo: "OPERACION_RECHAZADA",
                Motivo: raiz.TryGetProperty("error", out var error) ? error.GetString() : "La operacion fallo.");
        if (raiz.TryGetProperty("datos", out var datos) && datos.ValueKind == JsonValueKind.Object)
        {
            if (datos.TryGetProperty("tiempoAgotado", out var tiempo) && tiempo.GetBoolean())
                return new(json, costo, Resultado: ResultadoFuncional.Incierto, ErrorCodigo: "TIEMPO_AGOTADO",
                    Motivo: "El proceso agoto el tiempo; sus efectos no estan confirmados.");
            if (datos.TryGetProperty("codigoSalida", out var salida) && salida.GetInt32() != 0)
                return new(json, costo, Resultado: ResultadoFuncional.FalloRecuperable, ErrorCodigo: "SALIDA_NO_CERO",
                    Motivo: datos.TryGetProperty("error", out var error) ? error.GetString() : "El proceso termino con error.");
        }
        return new(json, costo);
    }

    public string Codigo => "DOCKER";

    // The planner enforces that read actions cannot execute commands or modify spaces.
    public bool PermiteRepetirLectura => true;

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
        var interpretado = Interpretar(resultado.Resultado, plan.Operacion.CostoMaximo);
        if (interpretado.Resultado == ResultadoFuncional.Exito)
            EsquemaHerramienta.Validar(contexto.Accion.EsquemaSalida, resultado.Resultado);
        ReglasConfiguracion.JsonSeguro(resultado.Resultado, "resultado");
        await almacen.GuardarAsync(plan, resultado.Snapshots, limite.Token);
        return interpretado;
    }
}
