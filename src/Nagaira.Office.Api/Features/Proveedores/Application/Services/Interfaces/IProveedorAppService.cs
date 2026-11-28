using Nagaira.Office.Features.Proveedores.Application.Dtos;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Proveedores.Application.Services.Interfaces;

public interface IProveedorAppService : IRegistroAppService<Guid, GuardarProveedorDto, ProveedorDto>
{
}
