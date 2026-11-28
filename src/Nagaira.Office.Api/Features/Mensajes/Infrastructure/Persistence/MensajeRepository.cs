using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Mensajes.Infrastructure.Persistence;

public sealed class MensajeRepository(OfficeDbContext context)
    : RegistroRepository<Mensaje, Guid, MensajeDatos>(context), IMensajeRepository
{
    protected override Expression<Func<Mensaje, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
