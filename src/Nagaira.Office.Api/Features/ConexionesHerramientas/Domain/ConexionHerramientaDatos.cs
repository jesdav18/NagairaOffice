namespace Nagaira.Office.Features.ConexionesHerramientas.Domain;

public sealed record ConexionHerramientaDatos(
    string Codigo,
    string Nombre,
    string? Descripcion,
    string TipoAdaptador,
    string Configuracion,
    Guid? CredencialId);
