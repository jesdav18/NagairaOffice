using Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.ProveedorCredenciales.Application.Services.Interfaces;

public interface IProveedorCredencialAppService : IRegistroAppService<Guid, GuardarProveedorCredencialDto, ProveedorCredencialDto>
{
}
