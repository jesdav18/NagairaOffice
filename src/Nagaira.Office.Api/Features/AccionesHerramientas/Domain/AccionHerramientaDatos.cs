namespace Nagaira.Office.Features.AccionesHerramientas.Domain;

public sealed record AccionHerramientaDatos(
    Guid HerramientaId,
    string Codigo,
    int Version,
    string Nombre,
    string Descripcion,
    string EsquemaEntrada,
    string EsquemaSalida,
    string ConfiguracionOperacion,
    string RolesRecursos,
    bool RequiereRecurso,
    bool RequiereEntorno,
    Guid PermisoRequeridoId,
    string ClaseEfecto,
    string ModoIdempotencia,
    int TimeoutSegundos,
    long MaxResultadoBytes);
