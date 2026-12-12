using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class AnfitrionAmbiental(IServiceScopeFactory scopes, IOptions<RuntimeAmbientalOptions> options,
    TimeProvider reloj, ILogger<AnfitrionAmbiental> logger, PropiedadAnfitrionAmbiental propiedad, IConfirmadorCheckpointAmbiental confirmador,
    ILectorActualizacionAmbiental lector, CacheEntornosAmbientales cache) : BackgroundService, IAnfitrionAmbiental
{
    private readonly ConcurrentDictionary<Guid, OficinaAmbientalEnMemoria> oficinas = new();
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> avisos = new();
    private readonly ConcurrentDictionary<Guid, long> capacidadPendiente = new();
    private readonly SemaphoreSlim despertar = new(0, 1);
    private ConfiguracionAnfitrionAmbiental? configuracion;
    private volatile bool preparado;
    private string? errorAnfitrion;
    private string? errorMantenimiento;
    private readonly ConcurrentDictionary<Guid, string> erroresCarga = new();
    private readonly ConcurrentDictionary<Guid, byte> cargas = new();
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
        if (!Preparado)
        {
            return new("RECUPERANDO", false, [], errorAnfitrion,
                "RECUPERANDO", false);
        }
        var estadoAnfitrion = errorMantenimiento is null ? "ACTIVO" : "DEGRADADO";
        if (!oficinas.TryGetValue(oficina, out var estado))
        {
            var fallo = erroresCarga.GetValueOrDefault(oficina);
            return new(fallo is not null ? "SUSPENDIDA" : avisos.ContainsKey(oficina) || cargas.ContainsKey(oficina) ? "PREPARANDO" : "DETENIDA",
                false, [], fallo ?? errorMantenimiento, estadoAnfitrion, false);
        }
        estado.Observar(reloj.GetUtcNow());
        var lectura = estado.Cuadros.Leer(cursor);
        var permite = !estado.Cerrada && estado.Estado is EstadoOficinaEnAnfitrion.Preparada
            or EstadoOficinaEnAnfitrion.Simulando or EstadoOficinaEnAnfitrion.Degradada;
        return new(estado.Cerrada ? "DETENIDA" : estado.Estado.ToString().ToUpperInvariant(),
            lectura.RequiereResincronizacion, lectura.Cuadros,
            estado.ErrorOriginal ?? estado.ErrorCheckpoint ?? estado.ErrorLectura ?? estado.Motivo ?? errorMantenimiento,
            estadoAnfitrion, permite);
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
                errorAnfitrion = Describir(error);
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
            confirmador.ConfigurarConcurrencia(configuracion.MaxOficinasConcurrentes);
            lector.ConfigurarConcurrencia(configuracion.MaxOficinasConcurrentes);
            var repositorio = scope.ServiceProvider.GetRequiredService<IEntornoAmbientalRepository>();
            await repositorio.ExigirCortePreparadoAsync(stoppingToken);
            foreach (var oficina in await repositorio.OficinasPendientesAsync(stoppingToken))
            {
                avisos.TryAdd(oficina, DateTimeOffset.MinValue);
            }
        }
        errorAnfitrion = null;
        preparado = true;
        using var ciclo = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var pasos = new Dictionary<Guid, Task>();
        Task? administracion = null;
        var mantenimiento = reloj.GetUtcNow();
        try
        {
            while (!ciclo.IsCancellationRequested)
            {
                foreach (var terminado in pasos.Where(p => p.Value.IsCompleted).ToArray())
                {
                    pasos.Remove(terminado.Key);
                    await terminado.Value;
                }
                if (administracion?.IsCompleted == true)
                {
                    var terminada = administracion;
                    administracion = null;
                    await terminada;
                }
                var ahora = reloj.GetUtcNow();
                if (administracion is null && (ahora >= mantenimiento
                    || avisos.Keys.Any(id => !oficinas.ContainsKey(id)) && oficinas.Count < configuracion.MaxOficinasActivas
                        && capacidadPendiente.Count < avisos.Count))
                {
                    var mantener = ahora >= mantenimiento;
                    if (mantener)
                    {
                        mantenimiento = ahora.AddMilliseconds(configuracion.IntervaloDepuracionMilisegundos);
                    }
                    administracion = Task.Run(async () =>
                    {
                        if (mantener)
                        {
                            await MantenerAsync(ciclo.Token);
                        }
                        await CargarOficinasAsync(ciclo.Token);
                    }, ciclo.Token);
                }
                var disponibles = Math.Max(0, configuracion.MaxOficinasConcurrentes - pasos.Count);
                var listas = oficinas.Values.Where(o => !pasos.ContainsKey(o.Identidad.OficinaId) && o.ProximoPaso <= ahora)
                    .OrderBy(o => o.ProximoPaso).Take(disponibles).ToArray();
                foreach (var oficina in listas)
                {
                    pasos.Add(oficina.Identidad.OficinaId, Task.Run(async () => await ProcesarAsync(oficina, ciclo.Token), ciclo.Token));
                }
                var vencimientos = oficinas.Values
                    .Where(o => !pasos.ContainsKey(o.Identidad.OficinaId) && pasos.Count < configuracion.MaxOficinasConcurrentes)
                    .Select(o => o.ProximoPaso).ToList();
                if (administracion is null)
                {
                    vencimientos.Add(mantenimiento);
                }
                var espera = vencimientos.Count == 0 ? Timeout.InfiniteTimeSpan
                    : TimeSpan.FromMilliseconds(Math.Clamp((vencimientos.Min() - reloj.GetUtcNow()).TotalMilliseconds, 0, int.MaxValue));
                var operaciones = pasos.Values.ToList();
                if (administracion is not null)
                {
                    operaciones.Add(administracion);
                }
                await EsperarNovedadAsync(operaciones, espera, ciclo.Token);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            preparado = false;
            await ciclo.CancelAsync();
            var operaciones = pasos.Values.ToList();
            if (administracion is not null)
            {
                operaciones.Add(administracion);
            }
            try
            {
                await Task.WhenAll(operaciones);
            }
            catch (Exception error)
            {
                logger.LogWarning("Cierre de operaciones ambientales: {Causa}", Describir(error));
            }
            try
            {
                await Task.WhenAll(oficinas.Values.SelectMany(o => new Task?[] { o.EscrituraEnCurso, o.LecturaEnCurso }).OfType<Task>());
            }
            catch (Exception error)
            {
                logger.LogWarning("Escrituras ambientales pendientes de conciliacion: {Causa}", Describir(error));
            }
            foreach (var oficina in oficinas.Values)
            {
                oficina.EscrituraEnCurso = null;
            }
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
                cache.Liberar(oficina.Identidad.OficinaId);
                avisos.TryAdd(oficina.Identidad.OficinaId, oficina.UltimaObservacion);
            }
            oficinas.Clear();
            await propiedad.DisposeAsync();
        }
    }

    private async Task EsperarNovedadAsync(IReadOnlyList<Task> operaciones, TimeSpan demora, CancellationToken ct)
    {
        using var espera = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var aviso = despertar.WaitAsync(demora, espera.Token);
        await Task.WhenAny(operaciones.Append(aviso));
        await espera.CancelAsync();
        try
        {
            await aviso;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
        }
    }

    private static string Describir(Exception error)
    {
        return error is DomainConflictException or DomainValidationException or PersistenciaAmbientalPendienteException
            ? error.Message : FallosPersistencia.Describir(error);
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
            confirmador.ConfigurarConcurrencia(nueva.MaxOficinasConcurrentes);
            lector.ConfigurarConcurrencia(nueva.MaxOficinasConcurrentes);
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
            errorMantenimiento = null;
        }
        catch (Exception error) when (!ct.IsCancellationRequested && error is not PropiedadAmbientalPerdidaException)
        {
            errorMantenimiento ??= Describir(error);
            logger.LogWarning("Mantenimiento ambiental pendiente: {Causa}", errorMantenimiento);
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
            cargas.TryAdd(id, 0);
            avisos.TryRemove(id, out var observacion);
            capacidadPendiente.TryRemove(id, out _);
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
                erroresCarga.TryRemove(id, out _);
                if (oficina is not null)
                {
                    oficina.Observar(observacion);
                    cache.Retener(entorno);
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
                    catch (Exception recuperacion) when (!ct.IsCancellationRequested && recuperacion is not PropiedadAmbientalPerdidaException)
                    {
                        logger.LogWarning("La causa ambiental se conserva para conciliar {Oficina}: {Causa}", id, FallosPersistencia.Describir(recuperacion));
                    }
                }
                erroresCarga.TryAdd(id, Describir(error));
                logger.LogWarning("Recuperacion ambiental pendiente para {Oficina}: {Causa}", id, erroresCarga[id]);
            }
            finally
            {
                cargas.TryRemove(id, out _);
            }
        }
    }

    private async Task FinalizarLecturaAsync(OficinaAmbientalEnMemoria oficina)
    {
        if (oficina.LecturaEnCurso is not { } lectura)
        {
            return;
        }
        try
        {
            await lectura;
        }
        catch (Exception error)
        {
            logger.LogWarning("Lectura ambiental descartada al cerrar {Oficina}: {Causa}", oficina.Identidad.OficinaId, Describir(error));
        }
        oficina.LecturaEnCurso = null;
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
                await FinalizarLecturaAsync(oficina);
                cache.Liberar(oficina.Identidad.OficinaId);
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
                        await FinalizarLecturaAsync(oficina);
                        cache.Liberar(oficina.Identidad.OficinaId);
                        oficinas.TryRemove(oficina.Identidad.OficinaId, out _);
                        avisos.TryAdd(oficina.Identidad.OficinaId, DateTimeOffset.MinValue);
                        return;
                    }
                }
                catch (Exception recuperacion) when (!ct.IsCancellationRequested && recuperacion is not PropiedadAmbientalPerdidaException)
                {
                    logger.LogWarning("Conciliacion ambiental pendiente para {Oficina}: {Causa}", oficina.Identidad.OficinaId, FallosPersistencia.Describir(recuperacion));
                }
            }
            var config = oficina.Entorno.Configuracion;
            oficina.ErrorOriginal ??= Describir(error);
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
