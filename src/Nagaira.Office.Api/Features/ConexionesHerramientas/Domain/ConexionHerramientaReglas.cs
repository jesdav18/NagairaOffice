using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
namespace Nagaira.Office.Features.ConexionesHerramientas.Domain;

public sealed class ConexionHerramientaReglas(IntegridadReferencias referencias) : IReglasConfiguracion<ConexionHerramienta>
{
    public async Task ValidarAsync(ConexionHerramienta entidad, CancellationToken ct)
    {
        if (entidad.CredencialId.HasValue)
        {
            await referencias.ExigirAsync<ProveedorCredencial>(x => x.Id == entidad.CredencialId && x.OficinaId == entidad.OficinaId,
                "CredencialId", ct, !entidad.Activo);
        }
        await referencias.ExigirUnicoAsync<ConexionHerramienta>(x => x.Id != entidad.Id && x.OficinaId == entidad.OficinaId && x.Codigo == entidad.Codigo,
            "Ya existe una configuracion con ese codigo o version.", ct);
    }
}
