using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Conversaciones.Infrastructure.Persistence;

public sealed class ConversacionRepository(OfficeDbContext context)
    : RegistroRepository<Conversacion, Guid, ConversacionDatos>(context), IConversacionRepository
{
    protected override Expression<Func<Conversacion, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
