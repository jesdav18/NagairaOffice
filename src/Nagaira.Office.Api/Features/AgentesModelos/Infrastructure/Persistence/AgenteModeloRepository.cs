using Nagaira.Office.Features.AgentesModelos.Domain.Entities;
using Nagaira.Office.Features.AgentesModelos.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.AgentesModelos.Infrastructure.Persistence;

public sealed class AgenteModeloRepository(OfficeDbContext context)
    : RegistroRepository<AgenteModelo, AgenteModeloClave, AgenteModeloDatos>(context), IAgenteModeloRepository
{
    protected override Expression<Func<AgenteModelo, bool>> FiltrarClave(AgenteModeloClave clave)
    {
        return entidad => entidad.AgenteId == clave.AgenteId && entidad.ModeloId == clave.ModeloId;
    }
}
