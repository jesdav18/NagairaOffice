using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.EjecucionAislada.Application;
using Nagaira.Office.Features.EjecucionAislada.Domain;

namespace Nagaira.Office.Features.EjecucionAislada.Infrastructure;

public sealed class AlmacenEspacios(IOptions<DockerWorkerOptions> options, TimeProvider reloj) : IAlmacenEspacios
{
    private sealed record ArchivoSnapshot(string Archivo, long Bytes, string Hash, DateTimeOffset? Expira);
    private string Raiz => Path.GetFullPath(options.Value.DirectorioSnapshots);
    private string Indice => Path.Combine(Raiz, "indice.json");

    public async Task<IAsyncDisposable> BloquearAsync(PlanDocker plan, CancellationToken ct)
    {
        Directory.CreateDirectory(Raiz);
        var abiertos = new List<FileStream>();
        try
        {
            foreach (var clave in plan.Espacios.Select(x => Clave(plan, x)).Order(StringComparer.Ordinal))
                abiertos.Add(await AbrirBloqueo(clave, ct));
            return new Bloqueos(abiertos);
        }
        catch
        {
            foreach (var stream in abiertos) await stream.DisposeAsync();
            throw;
        }
    }

    public async Task<Dictionary<Guid, string>> LeerAsync(PlanDocker plan, CancellationToken ct)
    {
        var indice = await LeerIndice(ct);
        var result = new Dictionary<Guid, string>();
        foreach (var espacio in plan.Espacios)
        {
            if (!indice.TryGetValue(Clave(plan, espacio), out var archivo))
            {
                result[espacio.Id] = string.Empty;
                continue;
            }
            if (archivo.Bytes > plan.MaxSnapshot || archivo.Expira <= reloj.GetUtcNow())
                throw new InvalidOperationException("El espacio excede el limite o su retencion vencio. Requiere revision administrativa.");
            var bytes = await File.ReadAllBytesAsync(RutaArchivo(archivo.Archivo), ct);
            if (bytes.LongLength != archivo.Bytes || Convert.ToHexString(SHA256.HashData(bytes)) != archivo.Hash)
                throw new InvalidOperationException("El snapshot no supera la verificacion de integridad.");
            result[espacio.Id] = Convert.ToBase64String(bytes);
        }
        return result;
    }

    public async Task GuardarAsync(PlanDocker plan, IReadOnlyDictionary<Guid, string> snapshots, CancellationToken ct)
    {
        var escribibles = plan.Espacios.Where(x => x.Escritura).ToArray();
        if (!snapshots.Keys.Order().SequenceEqual(escribibles.Select(x => x.Id).Order()))
            throw new InvalidOperationException("El worker devolvio espacios no autorizados o incompletos.");
        if (escribibles.Length == 0) return;
        await using var bloqueo = await AbrirBloqueo("indice", ct);
        var indice = await LeerIndice(ct);
        var nuevos = new List<string>();
        var anteriores = new List<string>();
        var confirmado = false;
        var temporal = Path.Combine(Raiz, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            var disponibles = options.Value.MaxAlmacenamientoBytes - Directory.EnumerateFiles(Raiz, "*.tar").Sum(x => new FileInfo(x).Length);
            foreach (var espacio in escribibles)
            {
                var encoded = snapshots[espacio.Id];
                if (encoded.Length > plan.MaxSnapshot * 4L / 3 + 4) throw new InvalidOperationException("Snapshot excesivo.");
                var bytes = Convert.FromBase64String(encoded);
                if (bytes.Length > plan.MaxSnapshot || bytes.Length > disponibles) throw new InvalidOperationException("Cuota de snapshots agotada.");
                disponibles -= bytes.Length;
                var nombre = Guid.NewGuid().ToString("N") + ".tar";
                nuevos.Add(nombre);
                await using (var file = new FileStream(RutaArchivo(nombre), FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    8192, FileOptions.Asynchronous | FileOptions.WriteThrough))
                {
                    await file.WriteAsync(bytes, ct);
                    file.Flush(true);
                }
                var clave = Clave(plan, espacio);
                if (indice.TryGetValue(clave, out var previo)) anteriores.Add(previo.Archivo);
                var expira = plan.Entorno.RetencionSegundos == 0 ? (DateTimeOffset?)null : reloj.GetUtcNow().AddSeconds(plan.Entorno.RetencionSegundos);
                indice[clave] = new(nombre, bytes.Length, Convert.ToHexString(SHA256.HashData(bytes)), expira);
            }
            await using (var file = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                8192, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(file, indice, cancellationToken: ct);
                file.Flush(true);
            }
            ct.ThrowIfCancellationRequested();
            File.Move(temporal, Indice, true);
            confirmado = true;
        }
        finally
        {
            if (File.Exists(temporal)) File.Delete(temporal);
            foreach (var nombre in confirmado ? anteriores : nuevos)
            {
                try { File.Delete(RutaArchivo(nombre)); } catch (IOException) { }
            }
        }
    }

    private async Task<Dictionary<string, ArchivoSnapshot>> LeerIndice(CancellationToken ct)
    {
        if (!File.Exists(Indice)) return new();
        await using var file = new FileStream(Indice, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
            8192, FileOptions.Asynchronous);
        return await JsonSerializer.DeserializeAsync<Dictionary<string, ArchivoSnapshot>>(file, cancellationToken: ct)
            ?? throw new InvalidOperationException("Indice de espacios invalido.");
    }

    private static string Clave(PlanDocker plan, EspacioDocker espacio)
        => $"{plan.Oficina:N}-{plan.EntornoId:N}-{espacio.Id:N}-" + (espacio.Persistencia == "EFIMERO" ? plan.Ejecucion.ToString("N") : "persistente");

    private string RutaArchivo(string nombre)
    {
        if (nombre.Length != 36 || !nombre.EndsWith(".tar", StringComparison.Ordinal)
            || !Guid.TryParseExact(nombre[..32], "N", out _)) throw new InvalidOperationException("Nombre de snapshot invalido.");
        return Path.Combine(Raiz, nombre);
    }

    private async Task<FileStream> AbrirBloqueo(string clave, CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            try { return new FileStream(Path.Combine(Raiz, clave + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { await Task.Delay(TimeSpan.FromMilliseconds(100), ct); }
        }
    }

    private sealed class Bloqueos(List<FileStream> archivos) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            foreach (var archivo in archivos) await archivo.DisposeAsync();
        }
    }
}
