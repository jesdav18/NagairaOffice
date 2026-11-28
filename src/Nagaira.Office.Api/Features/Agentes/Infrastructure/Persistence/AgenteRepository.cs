using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Agentes.Infrastructure.Persistence;

public sealed class AgenteRepository(OfficeDbContext context)
    : RegistroRepository<Agente, Guid, AgenteDatos>(context), IAgenteRepository
{
    protected override Expression<Func<Agente, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
