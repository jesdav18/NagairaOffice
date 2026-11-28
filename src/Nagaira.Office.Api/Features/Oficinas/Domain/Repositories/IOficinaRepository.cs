using Nagaira.Office.Features.Oficinas.Domain.Entities;

namespace Nagaira.Office.Features.Oficinas.Domain.Repositories;

public interface IOficinaRepository
{
    Task AgregarAsync(Oficina oficina, CancellationToken cancellationToken);

    Task<Oficina?> ObtenerActivaAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Oficina>> ListarActivasAsync(CancellationToken cancellationToken);

    Task GuardarCambiosAsync(CancellationToken cancellationToken);

    Task ComprobarPersistenciaAsync(CancellationToken cancellationToken);

    Task<bool> ExistePoliticaActivaAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExisteAgenteEnOficinaAsync(Guid agenteId, Guid oficinaId, CancellationToken cancellationToken);
}
