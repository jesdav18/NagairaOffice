using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class AnfitrionAmbiental(IServiceScopeFactory scopes, IOptions<RuntimeAmbientalOptions> options,
    TimeProvider reloj, ILogger<AnfitrionAmbiental> logger, PropiedadAnfitrionAmbiental propiedad) : BackgroundService, IAnfitrionAmbiental
{
    private readonly ConcurrentDictionary<Guid, OficinaAmbientalEnMemoria> oficinas = new();
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> avisos = new();
    private readonly Dictionary<Guid, long> capacidadPendiente = [];
    private readonly SemaphoreSlim despertar = new(0, 1);
    private ConfiguracionAnfitrionAmbiental? configuracion;
    private volatile bool preparado;
    public bool Habilitado => options.Value.Habilitado;
    public bool Preparado => preparado;

    public void Despertar(Guid oficina)
    {
        if (oficinas.TryGetValue(oficina, out var estado))
        {
            estado.Observar(reloj.GetUtcNow());
            estado.AvisarComandos();
        }
        else
        {
            avisos.AddOrUpdate(oficina, reloj.GetUtcNow(), (_, _) => reloj.GetUtcNow());
        }
        ReintentarPreparacion();
    }

    public void ReintentarPreparacion()
    {
        try
        {
            despertar.Release();
        }
        catch (SemaphoreFullException)
        {
        }
    }

    public CuadrosAmbientalesDto Consultar(Guid oficina, CursorAmbiental? cursor)
    {
        if (!oficinas.TryGetValue(oficina, out var estado))
        {
            return new(avisos.ContainsKey(oficina) ? "PREPARANDO" : "DETENIDA", false, [], null);
        }
        estado.Observar(reloj.GetUtcNow());
        var lectura = estado.Cuadros.Leer(cursor);
        return new(estado.Cerrada ? "DETENIDA" : estado.Estado.ToString(), lectura.RequiereResincronizacion,
            lectura.Cuadros, estado.ErrorOriginal ?? estado.Motivo);
    }

    public void ValidarCapacidad(ConfiguracionAnfitrionAmbiental nueva)
    {
        nueva.Validar();
        ReglasRegistro.Requerir(oficinas.Count <= nueva.MaxOficinasActivas,
            "La capacidad no puede reducirse por debajo de las oficinas activas.");
        ReglasRegistro.Requerir(oficinas.Values.Sum(o => (decimal)o.Entorno.Configuracion.MaxBytesCuadros) <= nueva.MaxBytesCuadrosTotal,
            "La memoria no puede reducirse por debajo de la capacidad reservada por las oficinas activas.");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!Habilitado)
        {
            return;
        }
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await EjecutarCicloAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogError("El anfitrion ambiental espera recuperacion sin detener la API: {Causa}",
                    error is DomainValidationException or DomainConflictException ? error.Message : FallosPersistencia.Describir(error));
            }
            finally
            {
                preparado = false;
                await propiedad.DisposeAsync();
            }
            try
            {
                if (configuracion is null)
                {
                    await despertar.WaitAsync(stoppingToken);
                }
                else
                {
                    await despertar.WaitAsync(TimeSpan.FromMilliseconds(Math.Min(configuracion.IntervaloDepuracionMilisegundos, int.MaxValue)), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task EjecutarCicloAsync(CancellationToken stoppingToken)
    {
        if (!Habilitado)
        {
            return;
        }
        await using (var scope = scopes.CreateAsyncScope())
        {
            await propiedad.AdquirirAsync(scope.ServiceProvider.GetRequiredService<OfficeDbContext>(), stoppingToken);
            var settings = scope.ServiceProvider.GetRequiredService<IConfiguracionRuntimeAmbientalRepository>();
            ReglasRegistro.Requerir(await settings.EsquemaDisponibleAsync(stoppingToken), "El corte ambiental requiere V028.");
            configuracion = (await settings.LeerGlobalAsync(stoppingToken)).Anfitrion
                ?? throw new DomainValidationException("Configure el anfitrion antes del corte ambiental.");
            configuracion.Validar();
            var repositorio = scope.ServiceProvider.GetRequiredService<IEntornoAmbientalRepository>();
            await repositorio.ExigirCortePreparadoAsync(stoppingToken);
            foreach (var oficina in await repositorio.OficinasPendientesAsync(stoppingToken))
            {
                avisos.TryAdd(oficina, DateTimeOffset.MinValue);
            }
        }
        preparado = true;
        var mantenimiento = reloj.GetUtcNow();
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var ahora = reloj.GetUtcNow();
                if (ahora >= mantenimiento)
                {
                    await MantenerAsync(stoppingToken);
                    mantenimiento = ahora.AddMilliseconds(configuracion.IntervaloDepuracionMilisegundos);
                }
                await CargarOficinasAsync(stoppingToken);
                var listas = oficinas.Values.Where(o => o.ProximoPaso <= ahora).ToArray();
                await Parallel.ForEachAsync(listas, new ParallelOptions
                {
                    CancellationToken = stoppingToken,
                    MaxDegreeOfParallelism = configuracion.MaxOficinasConcurrentes
                }, ProcesarAsync);
                var siguiente = oficinas.Values.Select(o => o.ProximoPaso).Append(mantenimiento).Min();
                var espera = siguiente - reloj.GetUtcNow();
                if (espera > TimeSpan.Zero)
                {
                    await despertar.WaitAsync(TimeSpan.FromMilliseconds(Math.Min(espera.TotalMilliseconds, int.MaxValue)), stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            preparado = false;
            using var cierre = new CancellationTokenSource(TimeSpan.FromMilliseconds(configuracion.TiempoMaximoCierreMilisegundos), reloj);
            foreach (var oficina in oficinas.Values)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ProcesadorOficinaAmbiental>().GuardarParaReinicioAsync(oficina, cierre.Token);
                }
                catch (Exception error)
                {
                    logger.LogWarning("Checkpoint ambiental de cierre pendiente para {Oficina}: {Causa}", oficina.Identidad.OficinaId, FallosPersistencia.Describir(error));
                }
            }
            foreach (var oficina in oficinas.Values)
            {
                avisos.TryAdd(oficina.Identidad.OficinaId, oficina.UltimaObservacion);
            }
            oficinas.Clear();
            await propiedad.DisposeAsync();
        }
    }

    private async Task MantenerAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await propiedad.ExigirAsync(scope.ServiceProvider.GetRequiredService<OfficeDbContext>(), ct);
            var nueva = (await scope.ServiceProvider.GetRequiredService<IConfiguracionRuntimeAmbientalRepository>().LeerGlobalAsync(ct)).Anfitrion
                ?? throw new DomainValidationException("No se puede retirar la configuracion del anfitrion activo.");
            ValidarCapacidad(nueva);
            configuracion = nueva;
            capacidadPendiente.Clear();
            await scope.ServiceProvider.GetRequiredService<IComandosAmbientalesRepository>()
                .DepurarDetallesVencidosAsync(reloj.GetUtcNow(), nueva.TamanoLoteDepuracion, ct);
            foreach (var oficina in await scope.ServiceProvider.GetRequiredService<IEntornoAmbientalRepository>().OficinasPendientesAsync(ct))
            {
                if (oficinas.TryGetValue(oficina, out var estado))
                {
                    estado.AvisarComandos();
                }
                else
                {
                    avisos.TryAdd(oficina, DateTimeOffset.MinValue);
                }
            }
        }
        catch (Exception error) when (!ct.IsCancellationRequested && error is not PropiedadAmbientalPerdidaException)
        {
            logger.LogWarning("Mantenimiento ambiental pendiente: {Causa}", FallosPersistencia.Describir(error));
        }
    }

    private async Task CargarOficinasAsync(CancellationToken ct)
    {
        foreach (var id in avisos.Keys)
        {
            if (oficinas.ContainsKey(id))
            {
                avisos.TryRemove(id, out _);
                continue;
            }
            if (oficinas.Count >= configuracion!.MaxOficinasActivas)
            {
                break;
            }
            var memoriaDisponible = configuracion.MaxBytesCuadrosTotal
                - oficinas.Values.Sum(o => (decimal)o.Entorno.Configuracion.MaxBytesCuadros);
            if (capacidadPendiente.TryGetValue(id, out var requerida) && requerida > memoriaDisponible)
            {
                continue;
            }
            avisos.TryRemove(id, out var observacion);
            capacidadPendiente.Remove(id);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var entorno = await scope.ServiceProvider.GetRequiredService<IEntornoAmbientalRepository>().LeerAsync(id, ct);
                configuracion.ValidarCapacidad(entorno.Configuracion);
                if (oficinas.Values.Sum(o => (decimal)o.Entorno.Configuracion.MaxBytesCuadros) + entorno.Configuracion.MaxBytesCuadros > configuracion.MaxBytesCuadrosTotal)
                {
                    capacidadPendiente[id] = entorno.Configuracion.MaxBytesCuadros;
                    avisos.TryAdd(id, observacion);
                    continue;
                }
                var oficina = await scope.ServiceProvider.GetRequiredService<ProcesadorOficinaAmbiental>()
                    .CargarAsync(entorno, new BuzonCuadrosAmbientales(entorno.Configuracion), ct);
                if (oficina is not null)
                {
                    oficina.Observar(observacion);
                    oficinas.TryAdd(id, oficina);
                }
            }
            catch (Exception error) when (!ct.IsCancellationRequested && error is not PropiedadAmbientalPerdidaException)
            {
                if (error is DomainValidationException or DomainConflictException or System.Text.Json.JsonException or KeyNotFoundException)
                {
                    try
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<ProcesadorOficinaAmbiental>().RechazarInicializacionAsync(id,
                            error is DomainValidationException or DomainConflictException ? error.Message : FallosPersistencia.Describir(error), ct);
                    }
                    catch (Exception recuperacion) when (!ct.IsCancellationRequested)
                    {
                        logger.LogWarning("La causa ambiental se conserva para conciliar {Oficina}: {Causa}", id, FallosPersistencia.Describir(recuperacion));
                    }
                }
                logger.LogWarning("Recuperacion ambiental pendiente para {Oficina}: {Causa}", id, FallosPersistencia.Describir(error));
            }
        }
    }

    private async ValueTask ProcesarAsync(OficinaAmbientalEnMemoria oficina, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ProcesadorOficinaAmbiental>().PasoAsync(oficina, ct);
            oficina.EsperaReintento = 0;
            oficina.ErrorOriginal = null;
            if (oficina.Cerrada)
            {
                oficinas.TryRemove(oficina.Identidad.OficinaId, out _);
                avisos.TryAdd(oficina.Identidad.OficinaId, DateTimeOffset.MinValue);
            }
        }
        catch (Exception error) when (!ct.IsCancellationRequested && error is not PropiedadAmbientalPerdidaException)
        {
            if (error is DomainConflictException or DomainValidationException)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ProcesadorOficinaAmbiental>().ConciliarConflictoAsync(oficina, error.Message, ct);
                    if (oficina.Cerrada)
                    {
                        oficinas.TryRemove(oficina.Identidad.OficinaId, out _);
                        avisos.TryAdd(oficina.Identidad.OficinaId, DateTimeOffset.MinValue);
                        return;
                    }
                }
                catch (Exception recuperacion) when (!ct.IsCancellationRequested)
                {
                    logger.LogWarning("Conciliacion ambiental pendiente para {Oficina}: {Causa}", oficina.Identidad.OficinaId, FallosPersistencia.Describir(recuperacion));
                }
            }
            var config = oficina.Entorno.Configuracion;
            oficina.ErrorOriginal ??= FallosPersistencia.Describir(error);
            oficina.Estado = EstadoOficinaEnAnfitrion.SuspendidaPorPersistencia;
            oficina.EsperaReintento = oficina.EsperaReintento == 0 ? config.ReintentoInicialMilisegundos
                : oficina.EsperaReintento >= config.ReintentoMaximoMilisegundos / config.FactorReintento
                    ? config.ReintentoMaximoMilisegundos : oficina.EsperaReintento * config.FactorReintento;
            oficina.ProximoPaso = reloj.GetUtcNow().AddMilliseconds((double)oficina.EsperaReintento);
            oficina.AvisarComandos();
            logger.LogWarning("Oficina ambiental {Oficina} suspendida hasta conciliar: {Causa}", oficina.Identidad.OficinaId, oficina.ErrorOriginal);
        }
    }
}
