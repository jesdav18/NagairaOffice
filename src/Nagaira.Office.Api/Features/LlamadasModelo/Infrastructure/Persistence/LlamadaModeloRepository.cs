using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.LlamadasModelo.Infrastructure.Persistence;

public sealed class LlamadaModeloRepository(OfficeDbContext context)
    : RegistroRepository<LlamadaModelo, Guid, LlamadaModeloDatos>(context), ILlamadaModeloRepository
{
    protected override Expression<Func<LlamadaModelo, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
