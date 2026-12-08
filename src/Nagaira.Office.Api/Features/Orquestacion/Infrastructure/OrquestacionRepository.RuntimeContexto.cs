using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task<object> CatalogoRuntime(Ejecucion ejecucion, IReadOnlyCollection<string> adaptadores, CancellationToken ct)
    {
        var oficina = ejecucion.OficinaId;
        var acciones = await (from accion in db.Set<AccionHerramienta>()
            join herramienta in db.Set<Herramienta>() on accion.HerramientaId equals herramienta.Id
            join asignacion in db.Set<AgenteHerramienta>() on herramienta.Id equals asignacion.HerramientaId
            join conexion in db.Set<ConexionHerramienta>() on herramienta.ConexionId equals conexion.Id
            where accion.OficinaId == oficina && accion.Activo && herramienta.Activo
                && (herramienta.OficinaId == oficina || herramienta.OficinaId == null)
                && asignacion.OficinaId == oficina && asignacion.AgenteId == ejecucion.AgenteId && asignacion.Activo
                && conexion.OficinaId == oficina && conexion.Activo
                && adaptadores.Contains(conexion.TipoAdaptador)
            select accion).AsNoTracking().Distinct().ToArrayAsync(ct);
        var recursos = await db.Set<RecursoTrabajo>().AsNoTracking().Where(x => x.OficinaId == oficina && x.Activo
            && (x.ModoComparticion != "INDIVIDUAL" || x.AgentePropietarioId == ejecucion.AgenteId)).ToArrayAsync(ct);
        var reglas = await db.Set<AgentePermiso>().AsNoTracking().Where(x => x.OficinaId == oficina && x.AgenteId == ejecucion.AgenteId).ToArrayAsync(ct);
        var entornos = await db.Set<EntornoEjecucion>().AsNoTracking()
            .Where(x => x.OficinaId == oficina && x.Activo
                && (ejecucion.EntornoEjecucionId == null || x.Id == ejecucion.EntornoEjecucionId))
            .Select(x => x.Id).ToArrayAsync(ct);
        var disponibles = new List<object>();
        foreach (var accion in acciones)
        {
            IEnumerable<Guid?> candidatosEntorno = accion.RequiereEntorno
                ? entornos.Select(x => (Guid?)x)
                : ejecucion.EntornoEjecucionId.HasValue
                    ? entornos.Select(x => (Guid?)x)
                    : new Guid?[] { null };
            foreach (var entornoId in candidatosEntorno)
            {
                AgregarOpcionRuntime(ejecucion, accion, entornoId, recursos, reglas, disponibles);
            }
        }
        return disponibles;
    }

    private void AgregarOpcionRuntime(Ejecucion ejecucion, AccionHerramienta accion, Guid? entornoId,
        IReadOnlyCollection<RecursoTrabajo> recursos, AgentePermiso[] reglas, List<object> disponibles)
    {
        var oficina = ejecucion.OficinaId;
        using var roles = JsonDocument.Parse(accion.RolesRecursos);
        var opciones = new List<object>();
        var completa = true;
        foreach (var rol in roles.RootElement.EnumerateObject())
        {
            var modo = rol.Value.GetProperty("modoAcceso").GetString()!;
            var tipos = rol.Value.GetProperty("tipos").EnumerateArray().Select(x => x.GetString()).ToArray();
            var candidatos = recursos.Where(x => tipos.Contains(x.Tipo)
                && (x.EntornoEjecucionId == null || x.EntornoEjecucionId == entornoId)).Select(recurso => new
            {
                recursoId = recurso.Id, recurso.Nombre, recurso.Tipo, modoAcceso = modo,
                autorizacion = AutorizacionHerramientas.Evaluar(reglas, new(oficina, ejecucion.AgenteId,
                    accion.PermisoRequeridoId, accion.HerramientaId, accion.Id, recurso.Id,
                    entornoId, modo), Ahora).Nivel
            }).Where(x => x.autorizacion != "PROHIBIDO").ToArray();
            if (candidatos.Length == 0) completa = false;
            opciones.Add(new { rol = rol.Name, recursos = candidatos });
        }
        if (!completa) return;
        var nivel = AutorizacionHerramientas.Evaluar(reglas, new(oficina, ejecucion.AgenteId,
            accion.PermisoRequeridoId, accion.HerramientaId, accion.Id, null,
            entornoId, accion.ClaseEfecto), Ahora).Nivel;
        if (opciones.Count == 0 && nivel == "PROHIBIDO") return;
        disponibles.Add(new
        {
            accionId = accion.Id, accion.Nombre, accion.Descripcion,
            esquemaEntrada = JsonSerializer.Deserialize<JsonElement>(accion.EsquemaEntrada),
            recursosPorRol = opciones, entornoId,
            autorizacionSinRecurso = opciones.Count == 0 ? nivel : null
        });
    }
}
