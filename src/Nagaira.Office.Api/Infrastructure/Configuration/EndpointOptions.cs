using System.ComponentModel.DataAnnotations;

namespace Nagaira.Office.Infrastructure.Configuration;

public sealed class EndpointOptions
{
    public const string SectionName = "Endpoints";

    [Required]
    public string Oficinas { get; set; } = string.Empty;

    [Required]
    public string Liveness { get; set; } = string.Empty;

    [Required]
    public string Readiness { get; set; } = string.Empty;

    public Dictionary<string, string> Features { get; set; } = new() { ["Presupuestos"] = "api/presupuestos", ["JerarquiaAgentes"] = "api/agentes/jerarquia", ["IntegracionesHerramientas"] = "api/capacidades/integraciones", ["InvocacionHerramienta"] = "api/herramientas/invocaciones", ["Orquestacion"] = "api/orquestacion", ["ConexionHerramienta"] = "api/capacidades/conexiones", ["EntornoEjecucion"] = "api/capacidades/entornos", ["RecursoTrabajo"] = "api/capacidades/recursos", ["AccionHerramienta"] = "api/capacidades/acciones", ["CapacidadesConfiguracion"] = "api/capacidades/configuracion" };
}
