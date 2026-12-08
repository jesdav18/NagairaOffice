using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;

namespace Nagaira.Office.Features.CapacidadesConfiguracion.Domain;

public sealed class ReglasCapacidades(IntegridadReferencias referencias, IIntegridadRepository integridad)
{
    public async Task HerramientaAsync(Herramienta entidad, CancellationToken ct)
    {
        ReglasConfiguracion.JsonSeguro(entidad.Configuracion, "Configuracion");
        if (entidad.ConexionId.HasValue)
        {
            await referencias.ExigirAsync<ConexionHerramienta>(x => x.Id == entidad.ConexionId && x.OficinaId == entidad.OficinaId && (!entidad.Activo || x.Activo),
                "ConexionId", ct, !entidad.Activo);
        }
    }

    public async Task CredencialAsync(ProveedorCredencial entidad, CancellationToken ct)
    {
        if (entidad.ProveedorId.HasValue)
        {
            await referencias.ExigirAsync<Proveedor>(x => x.Id == entidad.ProveedorId, "ProveedorId", ct);
        }
    }

    public async Task AsignacionAsync(Guid oficina, Guid agente, Guid herramienta, CancellationToken ct)
    {
        await referencias.ExigirAsync<Agente>(x => x.Id == agente && x.OficinaId == oficina, "AgenteId", ct);
        await referencias.ExigirAsync<Herramienta>(x => x.Id == herramienta && (x.OficinaId == oficina || x.OficinaId == null), "HerramientaId", ct);
    }

    public async Task PermisoAsync(AgentePermiso entidad, CancellationToken ct)
    {
        await referencias.ExigirAsync<Agente>(x => x.Id == entidad.AgenteId && x.OficinaId == entidad.OficinaId, "AgenteId", ct, !entidad.Activo);
        await referencias.ExigirAsync<Permiso>(x => x.Id == entidad.PermisoId, "PermisoId", ct, !entidad.Activo);
        if (entidad.HerramientaId.HasValue)
        {
            await referencias.ExigirAsync<Herramienta>(x => x.Id == entidad.HerramientaId
                && (x.OficinaId == entidad.OficinaId || x.OficinaId == null), "HerramientaId", ct, !entidad.Activo);
        }
        if (entidad.AccionHerramientaId.HasValue)
        {
            await referencias.ExigirAsync<AccionHerramienta>(x => x.Id == entidad.AccionHerramientaId && x.OficinaId == entidad.OficinaId
                && x.HerramientaId == entidad.HerramientaId && x.PermisoRequeridoId == entidad.PermisoId && (!entidad.Activo || x.Activo), "AccionHerramientaId", ct, !entidad.Activo);
        }
        await RecursoAsync(entidad, ct);
        if (entidad.EntornoId.HasValue)
        {
            await referencias.ExigirAsync<EntornoEjecucion>(x => x.Id == entidad.EntornoId && x.OficinaId == entidad.OficinaId && (!entidad.Activo || x.Activo), "EntornoId", ct, !entidad.Activo);
        }
    }

    private async Task RecursoAsync(AgentePermiso entidad, CancellationToken ct)
    {
        if (!entidad.RecursoId.HasValue)
        {
            return;
        }
        var recurso = await integridad.ObtenerAsync<RecursoTrabajo>(x => x.Id == entidad.RecursoId && x.OficinaId == entidad.OficinaId && (!entidad.Activo || x.Activo), ct)
            ?? throw new DomainValidationException("Recurso no disponible en esta oficina.");
        ReglasRegistro.Requerir(!entidad.Activo || entidad.NivelAutorizacion == "PROHIBIDO" || recurso.ModoComparticion != "INDIVIDUAL"
            || recurso.AgentePropietarioId == entidad.AgenteId, "El espacio individual pertenece a otro agente.");
        ReglasRegistro.Requerir(entidad.EntornoId is null || recurso.EntornoEjecucionId is null
            || entidad.EntornoId == recurso.EntornoEjecucionId, "El entorno no corresponde al espacio.");
    }
}
