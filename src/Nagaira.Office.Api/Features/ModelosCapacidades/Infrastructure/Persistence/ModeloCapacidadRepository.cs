using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.ModelosCapacidades.Infrastructure.Persistence;

public sealed class ModeloCapacidadRepository(OfficeDbContext context)
    : RegistroRepository<ModeloCapacidad, ModeloCapacidadClave, ModeloCapacidadDatos>(context), IModeloCapacidadRepository
{
    protected override Expression<Func<ModeloCapacidad, bool>> FiltrarClave(ModeloCapacidadClave clave)
    {
        return entidad => entidad.ModeloId == clave.ModeloId && entidad.CapacidadId == clave.CapacidadId;
    }
}
