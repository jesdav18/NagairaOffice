using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Repositories;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Oficinas.Infrastructure.Persistence;

public sealed class OficinaRepository(OfficeDbContext dbContext) : IOficinaRepository
{
    public async Task AgregarAsync(Oficina oficina, CancellationToken cancellationToken)
    {
        await dbContext.Oficinas.AddAsync(oficina, cancellationToken);
    }

    public Task<Oficina?> ObtenerActivaAsync(Guid id, CancellationToken cancellationToken)
    {
        return dbContext.Oficinas.SingleOrDefaultAsync(oficina => oficina.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Oficina>> ListarActivasAsync(CancellationToken cancellationToken)
    {
        return await dbContext.Oficinas
            .AsNoTracking()
            .OrderBy(oficina => oficina.FechaCreacion)
            .ThenBy(oficina => oficina.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task GuardarCambiosAsync(CancellationToken cancellationToken)
    {
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ComprobarPersistenciaAsync(CancellationToken cancellationToken)
    {
        await dbContext.Oficinas.AsNoTracking().OrderBy(oficina => oficina.Id).Take(1).ToListAsync(cancellationToken);
    }

    public Task<bool> ExistePoliticaActivaAsync(Guid id, CancellationToken cancellationToken)
    {
        return dbContext.Set<PoliticaEnrutamiento>().AnyAsync(politica => politica.Id == id, cancellationToken);
    }

    public Task<bool> ExisteAgenteEnOficinaAsync(Guid agenteId, Guid oficinaId, CancellationToken cancellationToken)
    {
        return dbContext.Set<Agente>().AnyAsync(agente => agente.Id == agenteId && agente.OficinaId == oficinaId, cancellationToken);
    }
}
