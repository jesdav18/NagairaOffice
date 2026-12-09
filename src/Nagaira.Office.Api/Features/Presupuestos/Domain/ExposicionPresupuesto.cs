using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Presupuestos.Domain;

public sealed record ConsumoPresupuesto(string? Moneda, decimal? Confirmado,
    decimal? Reservado, bool Liquidado);

public interface IExposicionPresupuesto
{
    decimal Validar(PoliticaPresupuesto politica, IReadOnlyCollection<ConsumoPresupuesto> consumos,
        decimal reserva, string moneda);
}

public sealed class ExposicionPresupuesto : IExposicionPresupuesto
{
    private void ExigirAdmision(bool condicion, string motivo)
    {
        if (!condicion)
        {
            throw new DomainConflictException(motivo);
        }
    }

    public decimal Validar(PoliticaPresupuesto politica, IReadOnlyCollection<ConsumoPresupuesto> consumos,
        decimal reserva, string moneda)
    {
        ExigirAdmision(reserva >= 0 && moneda == politica.Moneda,
            $"La operacion requiere una moneda compatible con {politica.Nombre}.");
        decimal exposicion = 0;
        foreach (var consumo in consumos)
        {
            if (consumo.Liquidado && consumo.Confirmado == 0)
            {
                continue;
            }

            ExigirAdmision(consumo.Moneda == politica.Moneda,
                $"Existen consumos sin moneda compatible en {politica.Nombre}; requieren conciliacion.");
            ExigirAdmision(consumo.Liquidado ? consumo.Confirmado.HasValue : consumo.Reservado.HasValue,
                $"Existen consumos sin costo ni cota confirmados en {politica.Nombre}; requieren conciliacion.");
            exposicion += consumo.Liquidado ? consumo.Confirmado!.Value
                : Math.Max(consumo.Reservado!.Value, consumo.Confirmado ?? 0);
        }

        ExigirAdmision(exposicion + reserva <= politica.Limite,
            $"Presupuesto insuficiente en {politica.Nombre}: exposicion {exposicion}, reserva {reserva}, limite {politica.Limite} {politica.Moneda}.");
        return exposicion;
    }
}
