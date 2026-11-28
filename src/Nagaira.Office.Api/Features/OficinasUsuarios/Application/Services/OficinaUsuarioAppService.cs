using Nagaira.Office.Features.OficinasUsuarios.Application.Dtos;
using Nagaira.Office.Features.OficinasUsuarios.Application.Interfaces;
using Nagaira.Office.Features.OficinasUsuarios.Application.Services.Interfaces;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Repositories;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.OficinasUsuarios.Application.Services;

public sealed class OficinaUsuarioAppService(
    IOficinaUsuarioDomainService domainService,
    IOficinaUsuarioRepository repository,
    IOficinaUsuarioMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<OficinaUsuario, OficinaUsuarioClave, OficinaUsuarioDatos, GuardarOficinaUsuarioDto, OficinaUsuarioDto>(
        domainService, repository, mapper, escritura), IOficinaUsuarioAppService
{
}
