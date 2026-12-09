namespace Nagaira.Office.Features.InvocacionesHerramientas.Domain;

public sealed record ObservacionOperacion(string Hash, string Resultado, ResultadoFuncional Estado,
    bool ReintentoTransitorio = false);

public static class RepeticionSinProgreso
{
    // Successful reads may legitimately verify or poll state. Only confirmed, repeated
    // non-transient failures without new successful evidence warrant this guard.
    public static bool Detectar(string hash, IEnumerable<ObservacionOperacion> historial, int maxReintentos)
    {
        var fallos = new List<ObservacionOperacion>();
        foreach (var observacion in historial.Reverse())
        {
            if (observacion.Estado == ResultadoFuncional.Exito) break;
            if (observacion.Hash == hash && observacion.Estado == ResultadoFuncional.FalloDefinitivo)
            {
                return true;
            }
            if (observacion.Hash == hash && observacion.Estado == ResultadoFuncional.FalloRecuperable
                && !observacion.ReintentoTransitorio) fallos.Add(observacion);
        }
        return fallos.GroupBy(x => x.Resultado).Any(x => x.Count() >= Math.Max(2, maxReintentos + 1));
    }
}
