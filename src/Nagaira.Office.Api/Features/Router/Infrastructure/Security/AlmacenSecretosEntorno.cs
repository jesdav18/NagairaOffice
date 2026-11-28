using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Security;

public sealed class AlmacenSecretosEntorno(IOptions<RouterOptions> options) : IAlmacenSecretos
{
    public Task<Secreto> ResolverAsync(CredencialRouter credencial, Guid oficinaId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (oficinaId != credencial.OficinaId || !credencial.Referencia.StartsWith("env:", StringComparison.Ordinal))
        {
            throw new FalloProveedor("REFERENCIA_SECRETO_INVALIDA");
        }
        var alias = credencial.Referencia[4..];
        if (!Regex.IsMatch(alias, "^[A-Z][A-Z0-9_]*$", RegexOptions.CultureInvariant))
        {
            throw new FalloProveedor("REFERENCIA_SECRETO_INVALIDA");
        }
        var nombre = $"{options.Value.PrefijoSecretos}{oficinaId:N}_{alias}";
        var valor = Environment.GetEnvironmentVariable(nombre);
        if (string.IsNullOrWhiteSpace(valor) || valor.Contains('\r') || valor.Contains('\n'))
        {
            throw new FalloProveedor("SECRETO_NO_DISPONIBLE");
        }
        return Task.FromResult(new Secreto(valor));
    }
}
