
namespace Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;

public sealed record OficinaUsuarioDatos(
    Guid OficinaId,
    Guid UsuarioId,
    string Rol);
