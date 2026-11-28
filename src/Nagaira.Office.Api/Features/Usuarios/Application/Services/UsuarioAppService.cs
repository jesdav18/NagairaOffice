using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Usuarios.Application.Dtos;
using Nagaira.Office.Features.Usuarios.Application.Interfaces;
using Nagaira.Office.Features.Usuarios.Application.Services.Interfaces;
using Nagaira.Office.Features.Usuarios.Domain.Entities;
using Nagaira.Office.Features.Usuarios.Domain.Repositories;
using Nagaira.Office.Features.Usuarios.Domain.Services.Interfaces;

namespace Nagaira.Office.Features.Usuarios.Application.Services;

public sealed class UsuarioAppService(
    IUsuarioDomainService domainService,
    IUsuarioRepository repository,
    IUsuarioMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Usuario, Guid, UsuarioDatos, GuardarUsuarioDto, UsuarioDto>(
        domainService, repository, mapper, escritura), IUsuarioAppService
{
}
