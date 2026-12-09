using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.JerarquiasAgentes.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.JerarquiasAgentes.Infrastructure;

public sealed class JerarquiaAgentesRepository(OfficeDbContext db) : IJerarquiaAgentesRepository
{
    public async Task<IReadOnlyList<SupervisionAgente>> ListarAsync(Guid oficina, CancellationToken ct)
    {
        return await db.Set<SupervisionAgente>().Where(x => x.OficinaId == oficina)
            .OrderBy(x => x.AgenteId).ThenBy(x => x.Version).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyCollection<Guid>> AgentesDisponiblesAsync(Guid oficina, CancellationToken ct)
    {
        return await db.Set<Agente>().Where(x => x.OficinaId == oficina && x.Activo)
            .Select(x => x.Id).ToArrayAsync(ct);
    }

    public async Task AgregarAsync(SupervisionAgente relacion, CancellationToken ct)
    {
        await db.Set<SupervisionAgente>().AddAsync(relacion, ct);
    }

    public async Task GuardarAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
    }
}
