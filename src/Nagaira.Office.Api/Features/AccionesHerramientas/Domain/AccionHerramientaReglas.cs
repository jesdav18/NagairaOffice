using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
namespace Nagaira.Office.Features.AccionesHerramientas.Domain;

public sealed class AccionHerramientaReglas(IntegridadReferencias referencias) : IReglasConfiguracion<AccionHerramienta>
{
    public async Task ValidarAsync(AccionHerramienta entidad, CancellationToken ct)
    {
        await referencias.ExigirAsync<Herramienta>(x => x.Id == entidad.HerramientaId && (x.OficinaId == entidad.OficinaId || x.OficinaId == null),
            "HerramientaId", ct, !entidad.Activo);
        await referencias.ExigirAsync<Permiso>(x => x.Id == entidad.PermisoRequeridoId, "PermisoRequeridoId", ct, !entidad.Activo);
        await referencias.ExigirUnicoAsync<AccionHerramienta>(x => x.Id != entidad.Id && x.OficinaId == entidad.OficinaId && x.HerramientaId == entidad.HerramientaId && x.Codigo == entidad.Codigo && x.Version == entidad.Version,
            "Ya existe una configuracion con ese codigo o version.", ct);
    }
}
