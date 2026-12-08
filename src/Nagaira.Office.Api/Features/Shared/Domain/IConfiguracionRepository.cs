namespace Nagaira.Office.Features.Shared.Domain;

public interface IConfiguracionRepository<T> where T : class, IConfiguracionOficina
{
    Task<IReadOnlyList<T>> ListarAsync(Guid oficina, CancellationToken ct);
    Task<T?> ObtenerAsync(Guid oficina, Guid id, CancellationToken ct);
    Task AgregarAsync(T entidad, CancellationToken ct);
    Task GuardarAsync(CancellationToken ct);
}

public interface IReglasConfiguracion<T>
{
    Task ValidarAsync(T entidad, CancellationToken ct);
}
