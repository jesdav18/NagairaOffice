using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public sealed class EfectoDecision
{
    private EfectoDecision()
    {
    }

    public Guid Id { get; private set; }
    public Guid DecisionEstadoId { get; private set; }
    public string ClaveOperacion { get; private set; } = string.Empty;
    public string Estado { get; private set; } = string.Empty;
    public DateTimeOffset FechaCreacion { get; private set; }
    public DateTimeOffset? FechaConfirmacion { get; private set; }

    public static EfectoDecision Preparar(Guid decision, string clave, DateTimeOffset ahora)
    {
        ReglasRegistro.Identificador(decision, nameof(decision));
        ReglasRegistro.Texto(clave, nameof(clave));
        return new EfectoDecision
        {
            Id = Guid.NewGuid(),
            DecisionEstadoId = decision,
            ClaveOperacion = clave,
            Estado = "PENDIENTE",
            FechaCreacion = ahora
        };
    }

    public void Resolver(bool aplicado, DateTimeOffset ahora)
    {
        var destino = aplicado ? "CONFIRMADO" : "DESCARTADO";
        ReglasRegistro.Requerir(Estado == "PENDIENTE" || Estado == destino,
            "El efecto ya tiene otro resultado.");
        if (Estado == destino)
        {
            return;
        }

        Estado = destino;
        FechaConfirmacion = ahora;
    }
}
