using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Proveedores.Domain.Services.Interfaces;

public interface IProveedorDomainService : IRegistroDomainService<Proveedor, Guid, ProveedorDatos>
{
}
