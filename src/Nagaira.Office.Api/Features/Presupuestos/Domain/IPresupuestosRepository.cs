namespace Nagaira.Office.Features.Presupuestos.Domain;

public interface IPresupuestosRepository
{
    Task BloquearAsync(Guid oficina, CancellationToken ct);
    Task<IReadOnlyList<PoliticaPresupuesto>> ListarAsync(Guid oficina, CancellationToken ct);
    Task GuardarAsync(PoliticaPresupuesto? nueva, CancellationToken ct);
}

public interface IAdmisionPresupuesto
{
    Task ReservarAsync(Guid ejecucion, Guid operacion, bool modelo, decimal costo,
        string moneda, CancellationToken ct);
}
