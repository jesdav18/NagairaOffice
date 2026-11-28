using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.ProveedorCredenciales.Infrastructure.Persistence;

public sealed class ProveedorCredencialRepository(OfficeDbContext context)
    : RegistroRepository<ProveedorCredencial, Guid, ProveedorCredencialDatos>(context), IProveedorCredencialRepository
{
    protected override Expression<Func<ProveedorCredencial, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
