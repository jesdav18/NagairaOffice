using Nagaira.Office.Features.Autenticacion.Domain;

namespace Nagaira.Office.Features.Autenticacion.Application;

public sealed class AccesoDto
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string Nombre { get; set; } = "";
}
public sealed record SesionUsuario(Guid Id, string Nombre, string Rol, string Sello);
public sealed class CrearMiembroDto
{
    public AccesoDto Cuenta { get; set; } = new();
    public Guid[] Oficinas { get; set; } = [];
    public string RolOficina { get; set; } = "LECTOR";
}
public interface ICredencialesRepository
{
    Task<bool> HayUsuariosAsync(CancellationToken ct);
    Task<CredencialUsuario?> BuscarAsync(string email, CancellationToken ct);
    Task<SesionUsuario?> SesionAsync(Guid id, CancellationToken ct);
    Task CrearInicialAsync(AccesoDto datos, string hash, CancellationToken ct);
    Task CrearMiembroAsync(CrearMiembroDto datos, string hash, CancellationToken ct);
}
public interface IPasswordUsuario
{
    string Crear(string password);
    bool Verificar(string? hash, string password);
}
public interface IAutenticacionAppService
{
    Task<bool> RequiereConfiguracionAsync(CancellationToken ct);
    Task<SesionUsuario> IngresarAsync(AccesoDto datos, CancellationToken ct);
    Task<SesionUsuario> InicializarAsync(AccesoDto datos, CancellationToken ct);
    Task CrearMiembroAsync(CrearMiembroDto datos, CancellationToken ct);
}
