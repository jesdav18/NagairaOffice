using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Shared.Infrastructure;

public sealed class ConfiguracionRepository<T>(OfficeDbContext db) : IConfiguracionRepository<T>
    where T : class, IConfiguracionOficina
{
    public async Task<IReadOnlyList<T>> ListarAsync(Guid oficina, CancellationToken ct)
    {
        return await db.Set<T>().AsNoTracking().Where(x => x.OficinaId == oficina).ToArrayAsync(ct);
    }

    public Task<T?> ObtenerAsync(Guid oficina, Guid id, CancellationToken ct)
    {
        return db.Set<T>().SingleOrDefaultAsync(x => x.Id == id && x.OficinaId == oficina, ct);
    }

    public async Task AgregarAsync(T entidad, CancellationToken ct)
    {
        await db.Set<T>().AddAsync(entidad, ct);
    }

    public async Task GuardarAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
    }
}
