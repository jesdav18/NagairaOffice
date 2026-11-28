using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.AgentesHerramientas.Infrastructure.Persistence;

public sealed class AgenteHerramientaRepository(OfficeDbContext context)
    : RegistroRepository<AgenteHerramienta, AgenteHerramientaClave, AgenteHerramientaDatos>(context), IAgenteHerramientaRepository
{
    protected override Expression<Func<AgenteHerramienta, bool>> FiltrarClave(AgenteHerramientaClave clave)
    {
        return entidad => entidad.AgenteId == clave.AgenteId && entidad.HerramientaId == clave.HerramientaId;
    }
}
