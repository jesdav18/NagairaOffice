using Nagaira.Office.Features.Artefactos.Application.Dtos;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Artefactos.Application.Interfaces;

public interface IArtefactoMapper : IRegistroMapper<Artefacto, GuardarArtefactoDto, ArtefactoDatos, ArtefactoDto>
{
}
