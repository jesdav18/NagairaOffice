using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Features.Usuarios.Domain.Entities;
using Nagaira.Office.Features.Usuarios.Domain.Repositories;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Usuarios.Infrastructure.Persistence;

public sealed class UsuarioRepository(OfficeDbContext context)
    : RegistroRepository<Usuario, Guid, UsuarioDatos>(context), IUsuarioRepository
{
    protected override Expression<Func<Usuario, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
