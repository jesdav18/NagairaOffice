using System.Text.Json;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;

public sealed partial class InvocacionHerramientaRepository
{
    private async Task<ContextoHerramienta> Contexto(Ejecucion ejecucion, SolicitarHerramienta pedido, CancellationToken ct)
    {
        var oficina = ejecucion.OficinaId;
        var accion = await db.Set<AccionHerramienta>().SingleOrDefaultAsync(x => x.Id == pedido.AccionId && x.OficinaId == oficina && x.Activo, ct) ?? throw new DomainValidationException("Accion no disponible. Usa accionId del catalogo.");
        var herramienta = await db.Set<Herramienta>().SingleAsync(x => x.Id == accion.HerramientaId && (x.OficinaId == oficina || x.OficinaId == null), ct);
        ReglasRegistro.Requerir(herramienta.Activo && await db.Set<Agente>().AnyAsync(x => x.Id == ejecucion.AgenteId && x.OficinaId == oficina, ct)
            && await db.Set<AgenteHerramienta>().AnyAsync(x => x.AgenteId == ejecucion.AgenteId && x.HerramientaId == herramienta.Id && x.OficinaId == oficina && x.Activo, ct),
            "El agente no tiene asignada esta herramienta.");
        ReglasRegistro.Requerir(await db.Set<Permiso>().AnyAsync(x => x.Id == accion.PermisoRequeridoId, ct), "Permiso no disponible.");
        var conexion = await db.Set<ConexionHerramienta>().SingleAsync(x => x.Id == herramienta.ConexionId && x.OficinaId == oficina && x.Activo, ct);
        ReglasRegistro.Requerir(conexion.CredencialId is null || conexion.TipoAdaptador is "REST" or "MCP_HTTP", "El adaptador no admite credenciales externas.");
        ReglasRegistro.Requerir(ejecucion.EntornoEjecucionId is null || ejecucion.EntornoEjecucionId == pedido.EntornoId,
            "La ejecucion esta vinculada a otro entorno.");
        EntornoEjecucion? entorno = null;
        if (pedido.EntornoId.HasValue)
            entorno = await db.Set<EntornoEjecucion>().SingleOrDefaultAsync(x => x.Id == pedido.EntornoId && x.OficinaId == oficina && x.Activo, ct) ?? throw new DomainValidationException("Entorno no disponible. Usa entornoId exacto del catalogo.");
        ReglasRegistro.Requerir(!accion.RequiereEntorno || entorno is not null, "La accion requiere un entorno.");
        ReglasConfiguracion.JsonSeguro(pedido.Parametros, "parametros");
        EsquemaHerramienta.Validar(accion.EsquemaEntrada, pedido.Parametros);
        var reglas = await db.Set<AgentePermiso>().AsNoTracking().Where(x => x.OficinaId == oficina && x.AgenteId == ejecucion.AgenteId && x.PermisoId == accion.PermisoRequeridoId).ToArrayAsync(ct);
        var general = AutorizacionHerramientas.Evaluar(reglas, new(oficina, ejecucion.AgenteId,
            accion.PermisoRequeridoId, herramienta.Id, accion.Id, null, pedido.EntornoId, accion.ClaseEfecto), Ahora);
        using var roles = JsonDocument.Parse(accion.RolesRecursos);
        ReglasRegistro.Requerir(pedido.Recursos.Select(r => (r.Rol, r.RecursoId)).Distinct().Count() == pedido.Recursos.Count,
            "Recurso repetido en el mismo rol.");
        var recursos = new List<RecursoAutorizado>();
        foreach (var uso in pedido.Recursos)
        {
            ReglasRegistro.Requerir(roles.RootElement.TryGetProperty(uso.Rol, out _), "Rol de recurso no declarado.");
            var rol = roles.RootElement.GetProperty(uso.Rol);
            var recurso = await db.Set<RecursoTrabajo>().SingleOrDefaultAsync(x => x.Id == uso.RecursoId && x.OficinaId == oficina && x.Activo, ct) ?? throw new DomainValidationException("Recurso no disponible. Usa recursoId exacto del catalogo.");
            ReglasRegistro.Requerir(rol.GetProperty("tipos").EnumerateArray().Any(x => x.GetString() == recurso.Tipo)
                && rol.GetProperty("modoAcceso").GetString() == uso.ModoAcceso, "El recurso no cumple el contrato del rol.");
            ReglasRegistro.Requerir(recurso.ModoComparticion != "INDIVIDUAL" || recurso.AgentePropietarioId == ejecucion.AgenteId,
                "El espacio individual pertenece a otro agente.");
            ReglasRegistro.Requerir(recurso.EntornoEjecucionId is null || recurso.EntornoEjecucionId == pedido.EntornoId,
                "El recurso pertenece a otro entorno.");
            ReglasRegistro.Requerir(recurso.CredencialId is null || conexion.TipoAdaptador is "REST" or "MCP_HTTP" or "DOCKER", "El adaptador no admite credenciales externas.");
            var permiso = AutorizacionHerramientas.Evaluar(reglas, new(oficina, ejecucion.AgenteId,
                accion.PermisoRequeridoId, herramienta.Id, accion.Id, recurso.Id, pedido.EntornoId, uso.ModoAcceso), Ahora);
            recursos.Add(new(recurso, uso, permiso));
        }
        ReglasRegistro.Requerir(roles.RootElement.EnumerateObject().All(r => recursos.Any(x => x.Uso.Rol == r.Name))
            && (!accion.RequiereRecurso || recursos.Count > 0), "Faltan recursos requeridos.");
        var niveles = recursos.Count > 0 ? recursos.Select(x => x.Autorizacion.Nivel).ToArray() : [general.Nivel];
        var nivel = niveles.Contains("PROHIBIDO") ? "PROHIBIDO" : niveles.Contains("REQUIERE_APROBACION") ? "REQUIERE_APROBACION" : "PERMITIDO";
        var evidencia = JsonSerializer.Serialize(new { general, recursos = recursos.Select(x => new { x.Uso, x.Autorizacion }), reglas = reglas.Select(x => new { x.Id, x.Version }) });
        var identificadores = recursos.Select(x => x.Recurso.CredencialId).Append(conexion.CredencialId)
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        var credenciales = await db.Set<ProveedorCredencial>().AsNoTracking().Where(x => identificadores.Contains(x.Id)
            && x.OficinaId == oficina && x.Activo && (x.FechaExpiracion == null || x.FechaExpiracion > Ahora))
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.Version }).ToArrayAsync(ct);
        ReglasRegistro.Requerir(credenciales.Length == identificadores.Length, "Credencial revocada o vencida.");
        var configuracion = JsonSerializer.Serialize(new
        {
            ejecucion.Id, ejecucion.AgenteId, accion = accion.DatosActuales(), accion.Revision,
            herramienta = new { herramienta.Id, herramienta.Version }, conexion = new { conexion.Id, conexion.Revision, conexion.TipoAdaptador, conexion.Configuracion, conexion.CredencialId }, credenciales,
            entorno = entorno is null ? null : new { entorno.Id, entorno.Revision, datos = entorno.DatosActuales() },
            recursos = recursos.OrderBy(x => x.Uso.Rol).ThenBy(x => x.Recurso.Id).Select(x => new { x.Uso, x.Recurso.Revision, datos = x.Recurso.DatosActuales() }),
            parametros = JsonOperacion.Canonico(pedido.Parametros)
        });
        return new(oficina, ejecucion.AgenteId, accion, pedido.Parametros, recursos, conexion.TipoAdaptador,
            configuracion, JsonOperacion.Hash(configuracion), nivel, evidencia);
    }
}
