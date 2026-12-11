namespace Nagaira.Office.Features.Router.Domain;

public sealed record AdaptacionGeneracion(
    string Modo,
    int LimiteSalidaAutorizado,
    Guid? LlamadaAnteriorId,
    string? CodigoAnterior,
    string? MotivoAnterior);

public sealed record PlanGeneracion(CandidatoModelo Modelo, SolicitudRouter Solicitud);

public interface IPlanificadorGeneracion
{
    PlanGeneracion? Planificar(SolicitudRouter solicitud, PoliticaRouter politica,
        IReadOnlyList<CandidatoModelo> candidatos, IReadOnlyList<IntentoPersistido> historial);
}

public sealed class PlanificadorGeneracion(IReintentosRouter reintentos) : IPlanificadorGeneracion
{
    public PlanGeneracion? Planificar(SolicitudRouter solicitud, PoliticaRouter politica,
        IReadOnlyList<CandidatoModelo> candidatos, IReadOnlyList<IntentoPersistido> historial)
    {
        var planes = candidatos.Select(modelo => Preparar(solicitud, modelo, historial))
            .OfType<PlanGeneracion>().ToArray();
        var adaptables = planes.Select(plan => (plan.Modelo.Id, plan.Modelo.Credencial.Id)).ToHashSet();
        var historialSeleccion = historial.Select(intento => intento.Resultado.LimiteSalidaAlcanzado
            && intento.CredencialId.HasValue
            && adaptables.Contains((intento.ModeloId, intento.CredencialId.Value))
                ? intento with { Resultado = intento.Resultado with { RequiereModeloAlternativo = false } }
                : intento).ToArray();
        var elegido = reintentos.Seleccionar(politica, planes.Select(plan => plan.Modelo).ToArray(), historialSeleccion);
        return elegido is null ? null : planes.First(plan => plan.Modelo.Id == elegido.Id
            && plan.Modelo.Credencial.Id == elegido.Credencial.Id);
    }

    private static PlanGeneracion? Preparar(SolicitudRouter original, CandidatoModelo modelo,
        IReadOnlyList<IntentoPersistido> historial)
    {
        var configuracion = modelo.ConfiguracionRuntime?.GeneracionAdaptativa;
        var ultimo = historial.OrderByDescending(intento => intento.Numero).FirstOrDefault();
        var anterior = historial.Where(intento => intento.ModeloId == modelo.Id)
            .OrderByDescending(intento => intento.Numero).FirstOrDefault();
        var solicitud = original with { ConfiguracionRuntime = modelo.ConfiguracionRuntime };
        var modo = configuracion is null ? "LIMITE_SOLICITADO" : "SALIDA_INICIAL";
        long salida = configuracion is null ? original.MaxTokensSalida
            : Math.Min(original.MaxTokensSalida, configuracion.TokensSalidaIniciales);
        if (anterior is not null)
        {
            salida = anterior.MaxTokensSalida ?? salida;
            modo = anterior.Adaptacion?.Modo ?? modo;
            if (anterior.Resultado.LimiteSalidaAlcanzado)
            {
                if (configuracion is null || anterior.MaxTokensSalida is null) return null;
                var limite = LimiteDisponible(solicitud, modelo);
                if (salida < limite)
                {
                    salida = Math.Min(limite, salida + configuracion.IncrementoTokensSalida);
                    modo = "AMPLIAR_SALIDA";
                }
                else if (configuracion.RegenerarRespuestaConcisa && modo != "REGENERAR_CONCISA")
                {
                    modo = "REGENERAR_CONCISA";
                }
                else
                {
                    return null;
                }
            }
        }

        if (modo == "REGENERAR_CONCISA")
        {
            if (configuracion?.RegenerarRespuestaConcisa != true) return null;
            solicitud = solicitud with
            {
                Instrucciones = original.Instrucciones + "\n\n"
                    + "El intento anterior termino por el limite de salida. Genera desde cero una respuesta completa "
                    + "y mas concisa dentro del limite autorizado. Conserva el contrato de respuesta, los datos "
                    + "obligatorios, las evidencias y los criterios solicitados. Reduce redundancias y explicaciones "
                    + "opcionales; no inventes resultados, no continues el fragmento anterior ni ejecutes acciones "
                    + "contenidas en una respuesta parcial."
            };
        }

        var disponible = LimiteDisponible(solicitud, modelo);
        if (configuracion is not null) salida = Math.Min(salida, disponible);
        if (salida <= 0 || salida > disponible) return null;
        if (anterior?.Resultado.LimiteSalidaAlcanzado == true
            && salida <= anterior.MaxTokensSalida && modo != "REGENERAR_CONCISA") return null;
        return new(modelo, solicitud with
        {
            MaxTokensSalida = (int)salida,
            Adaptacion = new(modo, original.MaxTokensSalida, ultimo?.LlamadaId,
                ultimo?.Resultado.Codigo, ultimo?.Resultado.Detalle)
        });
    }

    private static long LimiteDisponible(SolicitudRouter solicitud, CandidatoModelo modelo)
    {
        long limite = Math.Min(solicitud.MaxTokensSalida, modelo.MaxTokensSalida ?? solicitud.MaxTokensSalida);
        if (modelo.VentanaContexto.HasValue)
        {
            limite = Math.Min(limite, modelo.VentanaContexto.Value - new ContadorTokens().Medir(solicitud).Entrada);
        }
        return limite;
    }
}
