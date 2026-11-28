namespace Nagaira.Office.Features.Autenticacion.Domain;

public sealed class CredencialUsuario
{
    public Guid UsuarioId { get; private set; }
    public string EmailNormalizado { get; private set; } = "";
    public string PasswordHash { get; private set; } = "";
    public string SelloSeguridad { get; private set; } = "";
    public string Rol { get; private set; } = "";
    public bool EsInicial { get; private set; }

    public static CredencialUsuario Crear(Guid usuario, string email, string hash, string rol, bool inicial) => new()
    {
        UsuarioId = usuario, EmailNormalizado = email.Trim().ToUpperInvariant(), PasswordHash = hash,
        Rol = rol, EsInicial = inicial, SelloSeguridad = Guid.NewGuid().ToString("N")
    };
}
