
namespace Nagaira.Office.Features.Agentes.Domain.Entities;

public sealed record AgenteDatos(
    Guid OficinaId,
    Guid? PoliticaEnrutamientoId,
    Guid? UsuarioId,
    string Nombre,
    string? Descripcion,
    string Tipo,
    string Instrucciones);
