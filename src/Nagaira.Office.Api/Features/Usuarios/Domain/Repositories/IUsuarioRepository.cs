using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.Usuarios.Domain.Repositories;

public interface IUsuarioRepository : IRegistroRepository<Usuario, Guid>
{
}
