using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Nagaira.Office.Infrastructure.Persistence;

// Durable receipts, not business entities. Replay never executes external operations.
// Keep this directory and its Data Protection keys on persistent storage.
public sealed class RegistroRecuperacion(string directorio, IDataProtectionProvider proteccion, ILogger<RegistroRecuperacion>? logger = null)
{
    private readonly string raiz = Path.GetFullPath(directorio);
    private readonly IDataProtector protector = proteccion.CreateProtector("Nagaira.Office.Confirmaciones.v1");

    private sealed record Recibo<T>(Guid Id, T Contenido);

    private string Ruta(string tipo, Guid id, object? contenido = null)
    {
        if (tipo is not ("herramienta" or "modelo" or "interrupcion")) throw new ArgumentException("Tipo de confirmacion invalido.");
        var turno = contenido switch
        {
            ConfirmacionHerramienta herramienta => herramienta.Token,
            InterrupcionPersistencia interrupcion => interrupcion.Token,
            _ => id
        };
        return Path.Combine(raiz, tipo + "-" + id.ToString("N") + "-" + turno.ToString("N") + ".receipt");
    }

    public async Task GuardarAsync<T>(string tipo, Guid id, T contenido, CancellationToken ct)
    {
        Directory.CreateDirectory(raiz);
        var ruta = Ruta(tipo, id, contenido);
        var temporal = ruta + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var bytes = protector.Protect(JsonSerializer.SerializeToUtf8Bytes(new Recibo<T>(id, contenido)));
            await using (var archivo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                8192, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await archivo.WriteAsync(bytes, ct);
                archivo.Flush(true);
            }
            try { File.Move(temporal, ruta, false); }
            catch (IOException) when (File.Exists(ruta)) { /* Preserve the first durable receipt. */ }
        }
        finally { if (File.Exists(temporal)) File.Delete(temporal); }
    }

    public async Task<IReadOnlyList<(Guid Id, T Contenido)>> LeerAsync<T>(string tipo, CancellationToken ct)
    {
        _ = Ruta(tipo, Guid.Empty);
        var recibos = new List<(Guid, T)>();
        if (!Directory.Exists(raiz)) return recibos;
        foreach (var ruta in Directory.EnumerateFiles(raiz, tipo + "-*.receipt"))
        {
            byte[] bytes;
            try { bytes = await File.ReadAllBytesAsync(ruta, ct); }
            catch (FileNotFoundException) { continue; }
            try
            {
                var recibo = JsonSerializer.Deserialize<Recibo<T>>(protector.Unprotect(bytes))
                    ?? throw new InvalidDataException("Confirmacion de recuperacion invalida.");
                if (!string.Equals(Ruta(tipo, recibo.Id, recibo.Contenido), ruta, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Identidad de recibo invalida.");
                recibos.Add((recibo.Id, recibo.Contenido));
            }
            catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException or InvalidDataException)
            {
                logger?.LogError("Recibo {Archivo} conservado para revision: {Tipo}.", Path.GetFileName(ruta), ex.GetType().Name);
            }
        }
        return recibos;
    }

    public void Confirmar<T>(string tipo, Guid id, T contenido) => File.Delete(Ruta(tipo, id, contenido));
}

public sealed record InterrupcionPersistencia(Guid EjecucionId, Guid Token, DateTimeOffset Fecha, string Causa);
