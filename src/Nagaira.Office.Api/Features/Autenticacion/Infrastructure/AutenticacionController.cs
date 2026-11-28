using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nagaira.Office.Features.Autenticacion.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Autenticacion.Infrastructure;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AutenticacionController(IAutenticacionAppService service) : ControllerBase
{
    [HttpGet("estado"), AllowAnonymous]
    public async Task<IActionResult> Estado(CancellationToken ct) => Ok(new
    {
        autenticado = User.Identity?.IsAuthenticated == true,
        nombre = User.Identity?.Name,
        administrador = User.IsInRole("ADMIN"),
        requiereConfiguracion = await service.RequiereConfiguracionAsync(ct),
        puedeInicializar = EsLocal()
    });

    [HttpPost("ingresar"), AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> Ingresar(AccesoDto datos, CancellationToken ct)
    {
        ValidarOrigen();
        await CrearSesion(await service.IngresarAsync(datos, ct));
        return NoContent();
    }
    [HttpPost("inicializar"), AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> Inicializar(AccesoDto datos, CancellationToken ct)
    {
        ValidarOrigen();
        if (!EsLocal()) throw new AccesoDenegadoException("La cuenta inicial debe crearse desde el servidor local.");
        await CrearSesion(await service.InicializarAsync(datos, ct));
        return NoContent();
    }
    [HttpPost("salir")]
    public async Task<IActionResult> Salir()
    {
        ValidarOrigen();
        await HttpContext.SignOutAsync();
        return NoContent();
    }
    [HttpPost("miembros"), Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> CrearMiembro(CrearMiembroDto datos, CancellationToken ct)
    {
        ValidarOrigen();
        await service.CrearMiembroAsync(datos, ct);
        return NoContent();
    }
    private bool EsLocal() => HttpContext.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip)
        && (Request.Host.Host == "localhost" || (IPAddress.TryParse(Request.Host.Host, out var host) && IPAddress.IsLoopback(host)));
    private void ValidarOrigen()
    {
        if (Request.Headers["X-Nagaira-Request"] != "1") throw new AccesoDenegadoException("Origen de solicitud no permitido.");
        if (Request.Headers.Origin.Count > 0 && Request.Headers.Origin != $"{Request.Scheme}://{Request.Host}") throw new AccesoDenegadoException("Origen de solicitud no permitido.");
    }
    private Task CrearSesion(SesionUsuario usuario) => HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()), new Claim(ClaimTypes.Name, usuario.Nombre),
            new Claim(ClaimTypes.Role, usuario.Rol), new Claim("sello", usuario.Sello)
        ], CookieAuthenticationDefaults.AuthenticationScheme)), new AuthenticationProperties { IsPersistent = false });
}
