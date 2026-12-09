namespace Nagaira.Office.Features.Router.Domain;

public interface IReintentosRouter
{
    CandidatoModelo? Seleccionar(PoliticaRouter politica, IReadOnlyList<CandidatoModelo> candidatos,
        IReadOnlyList<IntentoPersistido> intentos);
}

public sealed class ReintentosRouter : IReintentosRouter
{
    public CandidatoModelo? Seleccionar(PoliticaRouter politica, IReadOnlyList<CandidatoModelo> candidatos,
        IReadOnlyList<IntentoPersistido> intentos)
    {
        var ultimo = intentos.OrderByDescending(x => x.Numero).FirstOrDefault();
        if (ultimo is not null && (!ultimo.ReintentableSeguro || ultimo.Numero >= politica.IntentosMaximos))
        {
            return null;
        }

        var agotados = intentos.Where(x => x.Resultado.RequiereModeloAlternativo)
            .Select(x => x.ModeloId).ToHashSet();
        var credencialesRechazadas = intentos.Where(x => x.Resultado.RequiereCredencialAlternativa)
            .Select(x => x.CredencialId).OfType<Guid>().ToHashSet();
        if (!politica.PermitirFallback)
        {
            var elegido = ultimo is null ? candidatos.FirstOrDefault()
                : candidatos.FirstOrDefault(x => x.Id == ultimo.ModeloId
                    && (ultimo.CredencialId == null || x.Credencial.Id == ultimo.CredencialId));
            return elegido is not null && !agotados.Contains(elegido.Id)
                && !credencialesRechazadas.Contains(elegido.Credencial.Id) ? elegido : null;
        }

        return candidatos.Where(x => !agotados.Contains(x.Id)
                && !credencialesRechazadas.Contains(x.Credencial.Id))
            .OrderBy(x => intentos.Count(i => i.ModeloId == x.Id
                && (i.CredencialId == null || i.CredencialId == x.Credencial.Id))).FirstOrDefault();
    }
}
