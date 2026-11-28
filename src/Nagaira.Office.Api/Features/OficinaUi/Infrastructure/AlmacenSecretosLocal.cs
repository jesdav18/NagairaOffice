using Microsoft.AspNetCore.DataProtection;
using Nagaira.Office.Features.OficinaUi.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Router.Infrastructure.Security;
using System.Security.Cryptography;

namespace Nagaira.Office.Features.OficinaUi.Infrastructure;

public sealed record UbicacionSecretos(string Directorio);

public sealed class AlmacenSecretosLocal(
    IDataProtectionProvider proteccion,
    UbicacionSecretos ubicacion,
    AlmacenSecretosEntorno entorno) : IAlmacenSecretos, ISecretosEditables
{
    public async Task<string> GuardarAsync(Guid oficinaId, Secreto secreto, CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new FalloProveedor("ALMACEN_LOCAL_REQUIERE_WINDOWS");
        }
        var id = Guid.NewGuid();
        var ruta = Ruta(oficinaId, id);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        var cifrado = Protector(oficinaId, id).Protect(secreto.Leer());
        await File.WriteAllTextAsync(ruta, cifrado, cancellationToken);
        return "local:" + id.ToString("N");
    }

    public async Task<Secreto> ResolverAsync(CredencialRouter credencial, Guid oficinaId, CancellationToken cancellationToken)
    {
        if (credencial.OficinaId != oficinaId)
        {
            throw new FalloProveedor("REFERENCIA_SECRETO_INVALIDA");
        }
        if (credencial.Referencia.StartsWith("env:", StringComparison.Ordinal))
        {
            return await entorno.ResolverAsync(credencial, oficinaId, cancellationToken);
        }
        if (!credencial.Referencia.StartsWith("local:", StringComparison.Ordinal)
            || !Guid.TryParseExact(credencial.Referencia[6..], "N", out var id))
        {
            throw new FalloProveedor("REFERENCIA_SECRETO_INVALIDA");
        }
        try
        {
            var cifrado = await File.ReadAllTextAsync(Ruta(oficinaId, id), cancellationToken);
            return new Secreto(Protector(oficinaId, id).Unprotect(cifrado));
        }
        catch (Exception error) when (error is IOException or CryptographicException or UnauthorizedAccessException)
        {
            throw new FalloProveedor("SECRETO_NO_DISPONIBLE");
        }
    }

    private IDataProtector Protector(Guid oficinaId, Guid id)
    {
        return proteccion.CreateProtector("Office.ProviderSecret", oficinaId.ToString("N"), id.ToString("N"));
    }

    private string Ruta(Guid oficinaId, Guid id)
    {
        return Path.Combine(ubicacion.Directorio, "credentials", oficinaId.ToString("N"), id.ToString("N") + ".encrypted");
    }
}
