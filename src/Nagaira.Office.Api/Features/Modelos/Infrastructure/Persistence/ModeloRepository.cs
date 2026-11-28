using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Modelos.Infrastructure.Persistence;

public sealed class ModeloRepository(OfficeDbContext context)
    : RegistroRepository<Modelo, Guid, ModeloDatos>(context), IModeloRepository
{
    protected override Expression<Func<Modelo, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
