using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.Usuarios.Domain.Services.Interfaces;

public interface IUsuarioDomainService : IRegistroDomainService<Usuario, Guid, UsuarioDatos>
{
}
