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
    private async Task<IReadOnlyList<object>> CatalogoRuntime(Guid oficina, Guid agenteId, Guid? entornoEjecucionId, IReadOnlyCollection<string> adaptadores, CancellationToken ct)
    {
        var acciones = await (from accion in db.Set<AccionHerramienta>()
            join herramienta in db.Set<Herramienta>() on accion.HerramientaId equals herramienta.Id
            join asignacion in db.Set<AgenteHerramienta>() on herramienta.Id equals asignacion.HerramientaId
            join conexion in db.Set<ConexionHerramienta>() on herramienta.ConexionId equals conexion.Id
            where accion.OficinaId == oficina && accion.Activo && herramienta.Activo
                && (herramienta.OficinaId == oficina || herramienta.OficinaId == null)
                && asignacion.OficinaId == oficina && asignacion.AgenteId == agenteId && asignacion.Activo
                && conexion.OficinaId == oficina && conexion.Activo
                && adaptadores.Contains(conexion.TipoAdaptador)
            select new { accion, conexion.TipoAdaptador }).AsNoTracking().Distinct().ToArrayAsync(ct);
        var recursos = await db.Set<RecursoTrabajo>().AsNoTracking().Where(x => x.OficinaId == oficina && x.Activo
            && (x.ModoComparticion != "INDIVIDUAL" || x.AgentePropietarioId == agenteId)).ToArrayAsync(ct);
        var reglas = await db.Set<AgentePermiso>().AsNoTracking().Where(x => x.OficinaId == oficina && x.AgenteId == agenteId).ToArrayAsync(ct);
        var entornos = await db.Set<EntornoEjecucion>().AsNoTracking()
            .Where(x => x.OficinaId == oficina && x.Activo
                && (entornoEjecucionId == null || x.Id == entornoEjecucionId))
            .Select(x => x.Id).ToArrayAsync(ct);
        var disponibles = new List<object>();
        foreach (var item in acciones)
        {
            var accion = item.accion;
            IEnumerable<Guid?> candidatosEntorno = accion.RequiereEntorno
                ? entornos.Select(x => (Guid?)x)
                : entornoEjecucionId.HasValue
                    ? entornos.Select(x => (Guid?)x)
                    : new Guid?[] { null };
            foreach (var entornoId in candidatosEntorno)
            {
                AgregarOpcionRuntime(oficina, agenteId, accion, item.TipoAdaptador, entornoId, recursos, reglas, disponibles);
            }
        }
        return disponibles;
    }

    private void AgregarOpcionRuntime(Guid oficina, Guid agenteId, AccionHerramienta accion, string adaptador, Guid? entornoId,
        IReadOnlyCollection<RecursoTrabajo> recursos, AgentePermiso[] reglas, List<object> disponibles)
    {
        using var roles = JsonDocument.Parse(accion.RolesRecursos);
        var opciones = new List<object>();
        var completa = true;
        foreach (var rol in roles.RootElement.EnumerateObject())
        {
            var modo = rol.Value.GetProperty("modoAcceso").GetString()!;
            var tipos = rol.Value.GetProperty("tipos").EnumerateArray().Select(x => x.GetString()).ToArray();
            var candidatos = recursos.Where(x => tipos.Contains(x.Tipo)
                && (x.EntornoEjecucionId == null || x.EntornoEjecucionId == entornoId)).Select((recurso, indice) => new
            {
                referencia = "r" + (indice + 1), recursoId = recurso.Id, recurso.Nombre, recurso.Tipo, modoAcceso = modo,
                autorizacion = AutorizacionHerramientas.Evaluar(reglas, new(oficina, agenteId,
                    accion.PermisoRequeridoId, accion.HerramientaId, accion.Id, recurso.Id,
                    entornoId, modo), Ahora).Nivel
            }).Where(x => x.autorizacion != "PROHIBIDO").ToArray();
            if (candidatos.Length == 0) completa = false;
            opciones.Add(new { rol = rol.Name, recursos = candidatos });
        }
        if (!completa) return;
        var nivel = AutorizacionHerramientas.Evaluar(reglas, new(oficina, agenteId,
            accion.PermisoRequeridoId, accion.HerramientaId, accion.Id, null,
            entornoId, accion.ClaseEfecto), Ahora).Nivel;
        if (opciones.Count == 0 && nivel == "PROHIBIDO") return;
        var esquema = System.Text.Json.Nodes.JsonNode.Parse(accion.EsquemaEntrada)!;
        if (adaptador == "DOCKER" && esquema["properties"] is System.Text.Json.Nodes.JsonObject propiedades)
        {
            var rolesDisponibles = JsonSerializer.SerializeToElement(opciones, Json);
            foreach (var (parametro, rolNombre) in new[] { ("recursoId", "espacio"), ("repositorioId", "repositorio") })
            {
                if (propiedades[parametro] is not System.Text.Json.Nodes.JsonObject propiedad) continue;
                var ids = rolesDisponibles.EnumerateArray().Where(r => r.GetProperty("rol").GetString() == rolNombre)
                    .SelectMany(r => r.GetProperty("recursos").EnumerateArray()).Select(r => r.GetProperty("recursoId").GetString()).Distinct().ToArray();
                if (ids.Length == 0) continue;
                propiedad["enum"] = JsonSerializer.SerializeToNode(ids);
                propiedad["description"] = $"UUID exacto del recurso con rol {rolNombre} en recursosPorRol. No usar nombres ni URLs.";
            }
        }
        disponibles.Add(new
        {
            referencia = "h" + (disponibles.Count + 1), adaptador, accionId = accion.Id, accion.Nombre, accion.Descripcion,
            esquemaEntrada = JsonSerializer.SerializeToElement(esquema),
            recursosPorRol = opciones, entornoId,
            autorizacionSinRecurso = opciones.Count == 0 ? nivel : null
        });
    }
}
