using System.Net.Mail;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Nagaira.Office.Features.Autenticacion.Domain;
using Nagaira.Office.Features.Autenticacion.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;

if (args.Contains("--help"))
{
    Console.WriteLine("Ejecutar desde la raiz del repositorio. Solicita email y nueva contrasena en una terminal interactiva. Usa la conexion Office de Development. No recibe contrasenas como argumentos.");
    return;
}
if (args.Length != 0 || Console.IsInputRedirected)
{
    Console.Error.WriteLine("Use una terminal interactiva sin argumentos. Consulte --help.");
    Environment.ExitCode = 1;
    return;
}
try
{
    Console.Write("Email de la cuenta: ");
    var email = (Console.ReadLine() ?? "").Trim().ToUpperInvariant();
    if (email.Length > 254 || !MailAddress.TryCreate(email, out _)) throw new InvalidOperationException("Email invalido.");
    var root = Path.GetFullPath("src/Nagaira.Office.Api");
    var configuration = new ConfigurationBuilder().SetBasePath(root)
        .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", optional: true)
        .AddEnvironmentVariables().Build();
    await using var db = new OfficeDbContext(new DbContextOptionsBuilder<OfficeDbContext>()
        .UseNpgsql(configuration.GetConnectionString("Office")).Options);
    var credential = await db.Set<CredencialUsuario>().AsNoTracking().SingleOrDefaultAsync(c => c.EmailNormalizado == email)
        ?? throw new InvalidOperationException("No existe una cuenta con ese email.");
    var password = ReadPassword("Nueva contrasena (12 a 256 caracteres): ");
    if (password.Length < 12) throw new InvalidOperationException("La contrasena debe tener al menos 12 caracteres.");
    if (password != ReadPassword("Repetir nueva contrasena: ")) throw new InvalidOperationException("Las contrasenas no coinciden. No se realizaron cambios.");
    var hash = new PasswordUsuario().Crear(password);
    var stamp = Guid.NewGuid().ToString("N");
    var affected = await db.Set<CredencialUsuario>()
        .Where(c => c.UsuarioId == credential.UsuarioId && c.SelloSeguridad == credential.SelloSeguridad)
        .ExecuteUpdateAsync(update => update.SetProperty(c => c.PasswordHash, hash).SetProperty(c => c.SelloSeguridad, stamp));
    if (affected != 1) throw new InvalidOperationException("La cuenta cambio durante la operacion. Volve a intentarlo.");
    Console.WriteLine("Contrasena restablecida. Ingresa con la nueva clave. Las sesiones anteriores quedaron invalidadas.");
}
catch (InvalidOperationException error)
{
    Console.Error.WriteLine(error.Message);
    Environment.ExitCode = 1;
}
catch (Exception)
{
    Console.Error.WriteLine("No se pudo completar el restablecimiento. Revise la conexion Office y la disponibilidad de la base.");
    Environment.ExitCode = 1;
}

static string ReadPassword(string prompt)
{
    Console.Write(prompt);
    var value = new StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Escape) throw new InvalidOperationException("Operacion cancelada sin cambios.");
        if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return value.ToString(); }
        if (key.Key == ConsoleKey.Backspace) { if (value.Length > 0) value.Length--; continue; }
        if (char.IsControl(key.KeyChar)) continue;
        if (value.Length == 256) throw new InvalidOperationException("La contrasena no puede superar 256 caracteres.");
        value.Append(key.KeyChar);
    }
}
