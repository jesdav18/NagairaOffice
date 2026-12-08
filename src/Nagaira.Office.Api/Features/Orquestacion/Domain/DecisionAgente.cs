namespace Nagaira.Office.Features.Orquestacion.Domain;
public sealed record DecisionAgente(string Accion, Guid? AgenteId = null, Guid? TareaId = null, string? Texto = null,
    string? Criterios = null, Guid[]? Dependencias = null, Guid? AprobacionId = null, string? AccionAutorizada = null);
