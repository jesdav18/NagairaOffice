using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.OficinasUsuarios.Infrastructure.Persistence;

public sealed class OficinaUsuarioRepository(OfficeDbContext context)
    : RegistroRepository<OficinaUsuario, OficinaUsuarioClave, OficinaUsuarioDatos>(context), IOficinaUsuarioRepository
{
    protected override Expression<Func<OficinaUsuario, bool>> FiltrarClave(OficinaUsuarioClave clave)
    {
        return entidad => entidad.OficinaId == clave.OficinaId && entidad.UsuarioId == clave.UsuarioId;
    }
}
