using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Repositories;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Solicitudes.Infrastructure.Persistence;

public sealed class SolicitudRepository(OfficeDbContext context)
    : RegistroRepository<Solicitud, Guid, SolicitudDatos>(context), ISolicitudRepository
{
    protected override Expression<Func<Solicitud, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
