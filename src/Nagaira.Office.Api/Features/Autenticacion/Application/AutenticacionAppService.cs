using Nagaira.Office.Features.Autenticacion.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Autenticacion.Application;

public sealed class AutenticacionAppService(ICredencialesRepository repository, IPasswordUsuario passwords) : IAutenticacionAppService
{
    public async Task<bool> RequiereConfiguracionAsync(CancellationToken ct) => !await repository.HayUsuariosAsync(ct);
    public async Task<SesionUsuario> IngresarAsync(AccesoDto datos, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(datos.Email) || datos.Email.Length > 254 || string.IsNullOrEmpty(datos.Password) || datos.Password.Length > 256) throw new AccesoDenegadoException("Credenciales invalidas.");
        var credencial = await repository.BuscarAsync(datos.Email.Trim().ToUpperInvariant(), ct);
        var coincide = passwords.Verificar(credencial?.PasswordHash, datos.Password);
        if (!coincide || credencial is null) throw new AccesoDenegadoException("Credenciales invalidas.");
        return await repository.SesionAsync(credencial.UsuarioId, ct) ?? throw new AccesoDenegadoException("Credenciales invalidas.");
    }
    public async Task<SesionUsuario> InicializarAsync(AccesoDto datos, CancellationToken ct)
    {
        if (await repository.HayUsuariosAsync(ct)) throw new DomainConflictException("La cuenta inicial ya existe.");
        ReglasCuenta.ValidarNueva(datos.Nombre, datos.Email, datos.Password);
        await repository.CrearInicialAsync(datos, passwords.Crear(datos.Password), ct);
        return await IngresarAsync(datos, ct);
    }
    public async Task CrearMiembroAsync(CrearMiembroDto datos, CancellationToken ct)
    {
        ReglasCuenta.ValidarNueva(datos.Cuenta.Nombre, datos.Cuenta.Email, datos.Cuenta.Password);
        ReglasCuenta.ValidarMembresias(datos.RolOficina, datos.Oficinas);
        await repository.CrearMiembroAsync(datos, passwords.Crear(datos.Cuenta.Password), ct);
    }
}
