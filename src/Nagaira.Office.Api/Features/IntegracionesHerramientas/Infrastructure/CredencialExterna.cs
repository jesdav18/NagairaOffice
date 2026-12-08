using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure;

public sealed class CredencialExterna(OfficeDbContext db, IAlmacenSecretos secretos, TimeProvider reloj) : ICredencialExterna
{
    public async Task<string?> ResolverAsync(PeticionExterna peticion, CancellationToken ct)
    {
        if (peticion.Conexion.Autenticacion == "NINGUNA")
        {
            ReglasRegistro.Requerir(peticion.CredencialId is null, "La conexion sin autenticacion no debe tener credencial.");
            return null;
        }
        var credencial = await db.Set<ProveedorCredencial>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == peticion.CredencialId && x.OficinaId == peticion.OficinaId && x.Activo, ct);
        ReglasRegistro.Requerir(credencial is not null && (credencial.FechaExpiracion is null || credencial.FechaExpiracion > reloj.GetUtcNow())
            && (peticion.VersionCredencial is null || credencial.Version == peticion.VersionCredencial), "Credencial no disponible o modificada.");
        using var destinos = JsonDocument.Parse(credencial!.DestinoAutorizado);
        ReglasRegistro.Requerir(destinos.RootElement.TryGetProperty("origenes", out var origenes)
            && origenes.EnumerateArray().Any(x => RedExterna.Destino(x.GetString()!).GetLeftPart(UriPartial.Authority)
                == peticion.Destino.GetLeftPart(UriPartial.Authority)), "La credencial no autoriza este destino.");
        var secreto = await secretos.ResolverAsync(new(credencial.Id, peticion.OficinaId,
            credencial.ProveedorId ?? Guid.Empty, credencial.SecretoReferencia), peticion.OficinaId, ct);
        var valor = secreto.Leer();
        ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(valor) && !valor.Contains('\r') && !valor.Contains('\n'), "Credencial invalida.");
        return valor;
    }
}
