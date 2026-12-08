using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.EjecucionAislada.Application;
using Nagaira.Office.Features.EjecucionAislada.Domain;

namespace Nagaira.Office.Features.EjecucionAislada.Infrastructure;

public sealed class ProcesoDocker(IOptions<DockerWorkerOptions> options, ITransporteGit? git = null) : IProcesoDocker
{
    public async Task<ResultadoDocker> EjecutarAsync(PlanDocker plan, string operacionId,
        IReadOnlyDictionary<Guid, string> snapshots, CancellationToken ct)
    {
        var nombre = "nagaira-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(operacionId))).ToLowerInvariant();
        using var detencion = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = detencion.Token;
        using var proceso = Crear(Argumentos(plan, nombre));
        try
        {
            proceso.Start();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new Nagaira.Office.Features.InvocacionesHerramientas.Application.HerramientaNoIniciadaException();
        }
        var maxRespuesta = checked((long)plan.MaxSnapshot * plan.Espacios.Count * 2 + plan.MaxSalida * 8L + 65536);
        var salida = Vigilar(LeerMensajes(proceso, plan, maxRespuesta, token), detencion);
        var errores = Vigilar(LeerLimitado(proceso.StandardError, plan.MaxSalida, token), detencion);
        try
        {
            var request = JsonSerializer.Serialize(new
            {
                operacion = plan.Operacion.Operacion, parametros = plan.Parametros,
                comandos = plan.Permisos.Comandos, variables = plan.Variables,
                segundos = plan.Entorno.TiempoMaximoSegundos,
                maxSalida = plan.MaxSalida, maxSnapshot = plan.MaxSnapshot, maxArchivos = plan.MaxArchivos,
                maxBytesGit = plan.Configuracion.MaxBytesGit,
                recursos = plan.Espacios.Select(x => new { id = x.Id, escritura = x.Escritura, snapshot = snapshots[x.Id] })
            }, JsonDocker.Opciones);
            await proceso.StandardInput.WriteLineAsync(request.AsMemory(), token);
            await proceso.StandardInput.FlushAsync(token);
            await Task.WhenAll(proceso.WaitForExitAsync(token), salida, errores);
            if (proceso.ExitCode != 0) throw new InvalidOperationException("El worker no confirmo el resultado.");
            using var respuesta = JsonDocument.Parse(await salida);
            var result = respuesta.RootElement.GetProperty("resultado").GetRawText();
            var archivos = respuesta.RootElement.GetProperty("snapshots").EnumerateObject()
                .ToDictionary(x => Guid.Parse(x.Name), x => x.Value.GetString()!);
            return new(result, archivos);
        }
        catch
        {
            if (salida.IsFaulted) await salida;
            if (errores.IsFaulted) await errores;
            throw;
        }
        finally
        {
            detencion.Cancel();
            if (!proceso.HasExited) proceso.Kill(true);
            await Retirar(nombre);
            try { await Task.WhenAll(salida, errores); } catch (Exception) { }
        }
    }

    private static async Task<T> Vigilar<T>(Task<T> trabajo, CancellationTokenSource detencion)
    {
        try { return await trabajo; }
        catch { detencion.Cancel(); throw; }
    }

    public IReadOnlyList<string> Argumentos(PlanDocker plan, string nombre)
    {
        var e = plan.Entorno;
        return ["--context", options.Value.Contexto, "run", "--rm", "--pull", "never", "--name", nombre,
            "--label", "nagaira.office=" + plan.Oficina, "--network", "none", "--read-only",
            "--cap-drop", "ALL", "--cap-add", "CHOWN", "--cap-add", "FOWNER", "--cap-add", "SETUID", "--cap-add", "SETGID",
            "--security-opt", "no-new-privileges", "--user", "0:0", "--pids-limit", e.LimiteProcesos.ToString(CultureInfo.InvariantCulture),
            "--memory", e.LimiteMemoriaBytes.ToString(CultureInfo.InvariantCulture), "--memory-swap", e.LimiteMemoriaBytes.ToString(CultureInfo.InvariantCulture),
            "--cpus", (e.LimiteCpuMillicores / 1000m).ToString(CultureInfo.InvariantCulture),
            "--tmpfs", "/workspace:rw,exec,nosuid,nodev,size=" + e.LimiteDiscoBytes.ToString(CultureInfo.InvariantCulture) + ",mode=0755",
            "--log-driver", "none", "--interactive", "--entrypoint", "/usr/bin/python3", plan.Configuracion.Imagen,
            "-I", "/opt/nagaira/worker.py"];
    }

    private Process Crear(IEnumerable<string> argumentos)
    {
        var start = new ProcessStartInfo(options.Value.Ejecutable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argumento in argumentos) start.ArgumentList.Add(argumento);
        start.Environment.Remove("DOCKER_HOST");
        start.Environment.Remove("DOCKER_CONTEXT");
        return new Process { StartInfo = start };
    }

    private async Task Retirar(string nombre)
    {
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.TiempoLimpiezaSegundos));
        using var proceso = Crear(["--context", options.Value.Contexto, "rm", "--force", nombre]);
        try
        {
            proceso.Start();
            var salida = LeerLimitado(proceso.StandardOutput, 65536, limite.Token);
            var error = LeerLimitado(proceso.StandardError, 65536, limite.Token);
            await Task.WhenAll(proceso.WaitForExitAsync(limite.Token), salida, error);
        }
        catch (OperationCanceledException)
        {
            if (!proceso.HasExited) proceso.Kill(true);
        }
    }

    private async Task<string> LeerMensajes(Process proceso, PlanDocker plan, long maximo, CancellationToken ct)
    {
        var buffer = new char[8192];
        var linea = new StringBuilder();
        string? final = null;
        var solicitudes = 0;
        var maxLinea = Math.Max(maximo, plan.Configuracion.MaxBytesGit * 2L + 65536);
        int count;
        while ((count = await proceso.StandardOutput.ReadAsync(buffer.AsMemory(), ct)) > 0)
        {
            for (var i = 0; i < count; i++)
            {
                if (buffer[i] != '\n')
                {
                    if (linea.Length >= maxLinea) throw new InvalidOperationException("Mensaje del worker excesivo.");
                    linea.Append(buffer[i]);
                    continue;
                }
                using var mensaje = JsonDocument.Parse(linea.ToString());
                linea.Clear();
                if (final is not null) throw new InvalidOperationException("Mensaje posterior al resultado final.");
                if (mensaje.RootElement.TryGetProperty("git", out var peticion))
                {
                    if (git is null || ++solicitudes > plan.Configuracion.MaxSolicitudesGit)
                        throw new InvalidOperationException("Transporte Git no disponible o limite alcanzado.");
                    var respuesta = await git.EnviarAsync(plan, JsonDocker.Leer<PeticionGit>(peticion.GetRawText()), ct);
                    await proceso.StandardInput.WriteLineAsync(JsonSerializer.Serialize(respuesta, JsonDocker.Opciones).AsMemory(), ct);
                    await proceso.StandardInput.FlushAsync(ct);
                }
                else final = mensaje.RootElement.GetRawText();
            }
        }
        return final ?? throw new InvalidOperationException("Worker sin resultado confirmado.");
    }

    private static async Task<string> LeerLimitado(StreamReader reader, long maximo, CancellationToken ct)
    {
        var result = new StringBuilder();
        var buffer = new char[8192];
        long bytes = 0;
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), ct)) != 0)
        {
            bytes += Encoding.UTF8.GetByteCount(buffer.AsSpan(0, count));
            if (bytes > maximo) throw new InvalidOperationException("El worker excedio el limite de salida.");
            result.Append(buffer, 0, count);
        }
        return result.ToString();
    }
}
