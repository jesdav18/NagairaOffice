namespace Nagaira.Office.Features.Presupuestos.Domain;

public sealed class AdmisionPresupuesto
{
    public Guid PoliticaId { get; private set; }
    public Guid? LlamadaModeloId { get; private set; }
    public Guid? InvocacionHerramientaId { get; private set; }
    public Guid OperacionId { get; private set; }
    public DateTimeOffset Fecha { get; private set; }

    private AdmisionPresupuesto()
    {
    }

    public static AdmisionPresupuesto Crear(Guid politica, Guid operacion, bool modelo, DateTimeOffset fecha)
    {
        return new AdmisionPresupuesto
        {
            PoliticaId = politica,
            OperacionId = operacion,
            LlamadaModeloId = modelo ? operacion : null,
            InvocacionHerramientaId = modelo ? null : operacion,
            Fecha = fecha.ToUniversalTime()
        };
    }
}
