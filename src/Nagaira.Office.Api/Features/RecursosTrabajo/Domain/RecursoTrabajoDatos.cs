namespace Nagaira.Office.Features.RecursosTrabajo.Domain;

public sealed record RecursoTrabajoDatos(
    string Codigo,
    string Nombre,
    string? Descripcion,
    string Tipo,
    string Localizador,
    string Configuracion,
    Guid? CredencialId,
    Guid? EntornoEjecucionId,
    string? ModoComparticion,
    Guid? AgentePropietarioId);
