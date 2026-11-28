using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Proveedores.Infrastructure.Persistence;

public sealed class ProveedorRepository(OfficeDbContext context)
    : RegistroRepository<Proveedor, Guid, ProveedorDatos>(context), IProveedorRepository
{
    protected override Expression<Func<Proveedor, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
