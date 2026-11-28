using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.ProveedorCredenciales.Domain.Services.Interfaces;

public interface IProveedorCredencialDomainService : IRegistroDomainService<ProveedorCredencial, Guid, ProveedorCredencialDatos>
{
}
