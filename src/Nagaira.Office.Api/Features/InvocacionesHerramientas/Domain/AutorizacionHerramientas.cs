using System.Text.Json;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Domain;

public sealed record AlcanceHerramienta(Guid Oficina, Guid Agente, Guid Permiso, Guid Herramienta,
    Guid Accion, Guid? Recurso, Guid? Entorno, string ModoAcceso);
public sealed record AutorizacionHerramienta(string Nivel, IReadOnlyList<Guid> Reglas);

public static class AutorizacionHerramientas
{
    public static AutorizacionHerramienta Evaluar(IEnumerable<AgentePermiso> reglas,
        AlcanceHerramienta alcance, DateTimeOffset ahora)
    {
        var aplicables = reglas.Where(r => r.Activo && r.OficinaId == alcance.Oficina
            && r.AgenteId == alcance.Agente && r.PermisoId == alcance.Permiso
            && (r.VigenteDesde is null || r.VigenteDesde <= ahora)
            && (r.VigenteHasta is null || r.VigenteHasta > ahora)
            && (r.HerramientaId is null || r.HerramientaId == alcance.Herramienta)
            && (r.AccionHerramientaId is null || r.AccionHerramientaId == alcance.Accion)
            && (r.RecursoId is null || r.RecursoId == alcance.Recurso)
            && (r.EntornoId is null || r.EntornoId == alcance.Entorno)).ToArray();
        var ids = aplicables.Select(r => r.Id).Order().ToArray();
        if (aplicables.Any(r => r.NivelAutorizacion == "PROHIBIDO"))
            return new("PROHIBIDO", ids);
        var autorizan = aplicables.Where(r => alcance.Recurso is null || r.RecursoId == alcance.Recurso).ToArray();
        if (autorizan.Length == 0 || aplicables.Any(r => !Admite(r.Restricciones, alcance.ModoAcceso)))
            return new("PROHIBIDO", ids);
        return new(aplicables.Any(r => r.NivelAutorizacion == "REQUIERE_APROBACION")
            ? "REQUIERE_APROBACION" : "PERMITIDO", ids);
    }

    private static bool Admite(string restricciones, string modo)
    {
        using var doc = JsonDocument.Parse(restricciones);
        foreach (var item in doc.RootElement.EnumerateObject())
        {
            if (item.Name != "modoAcceso" || item.Value.ValueKind != JsonValueKind.String)
                return false;
            var permitido = item.Value.GetString();
            if (permitido != "LECTURA_ESCRITURA" && permitido != modo)
                return false;
        }
        return true;
    }
}
