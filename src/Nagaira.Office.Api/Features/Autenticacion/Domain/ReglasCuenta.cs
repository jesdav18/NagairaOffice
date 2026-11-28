using System.Net.Mail;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Autenticacion.Domain;

public static class ReglasCuenta
{
    public static void ValidarNueva(string nombre, string email, string password)
    {
        if (!MailAddress.TryCreate(email, out _) || email.Length > 254 || string.IsNullOrWhiteSpace(nombre) || nombre.Length > 150 || string.IsNullOrEmpty(password) || password.Length < 12 || password.Length > 256)
            throw new DomainValidationException("Indique nombre, email valido y una contrasena de 12 a 256 caracteres.");
    }
    public static void ValidarMembresias(string rol, IEnumerable<Guid> oficinas)
    {
        if (rol is not ("EDITOR" or "LECTOR") || oficinas.Any(id => id == Guid.Empty)) throw new DomainValidationException("Rol u oficina invalida.");
    }
}
