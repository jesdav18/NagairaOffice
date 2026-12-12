using System.Collections.Immutable;
using System.Text.Json;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public sealed class ProcesadorOficinaAmbiental(MotorAmbiental motor, IEntornoAmbientalRepository entornos,
    ICheckpointAmbientalRepository checkpoints, IComandosAmbientalesRepository comandos, TimeProvider reloj, IConfiguracionRuntimeAmbientalRepository configuraciones, IConfirmadorCheckpointAmbiental confirmador, ILectorActualizacionAmbiental lector)
{
    private static readonly JsonSerializerOptions JsonWeb = new(JsonSerializerDefaults.Web);
    private const int FormatoCheckpoint = 1;

    public async Task<OficinaAmbientalEnMemoria?> CargarAsync(EntornoAmbientalActual entorno,
        ICuadrosAmbientalesEnMemoria cuadros, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var checkpoint = await checkpoints.CargarAsync(entorno.OficinaId, ct);
        var pendientes = await comandos.PendientesOrdenadosAsync(entorno.OficinaId, ct);
        var escena = new EscenaAmbiental(entorno.EscenaJson);
        var contexto = new ContextoRecuperacionAmbiental(entorno.OficinaId, entorno.RevisionId,
            entorno.VersionConfiguracion, checkpoint?.Identidad.Id, checkpoint?.Marca.Generacion, false);
        if (checkpoint is null && !pendientes.Any(c => c.Operacion == OperacionAmbiental.INICIAR
            && RecuperacionAmbiental.ValidarPendiente(c, contexto) is null))
        {
            await comandos.RechazarAsync(entorno.OficinaId, pendientes.Select(c => c.Id).ToImmutableArray(),
                "SESION_NO_DISPONIBLE", "El comando no tiene una sesion ambiental vigente.", Retencion(entorno), reloj.GetUtcNow(), ct);
            return null;
        }
        var incompatible = checkpoint is not null && (checkpoint.Identidad.RevisionId != entorno.RevisionId
            || checkpoint.Identidad.AparienciaId != entorno.AparienciaId
            || checkpoint.Marca.VersionConfiguracion != entorno.VersionConfiguracion
            || !CapturaCheckpointAmbiental.CorrespondeAlEntorno(checkpoint, entorno.Huella));
        ReglasRegistro.Requerir(checkpoint is null || checkpoint.Marca.Formato == FormatoCheckpoint,
            "El checkpoint requiere una conversion de formato antes de recuperar.");
        var actores = checkpoint is null ? motor.Crear(escena, ahora)
            : incompatible ? checkpoint.Actores.Select(a => JsonSerializer.Deserialize<ActorAmbiental>(a.EstadoJson)!).ToList()
            : CapturaCheckpointAmbiental.RestaurarActores(checkpoint, escena).ToList();
        if (checkpoint is null)
        {
            foreach (var actor in actores)
            {
                if (actor.PuestoId is null && entorno.Puestos.TryGetValue(actor.InstanciaId, out var puesto) && escena.Instancias.ContainsKey(puesto))
                {
                    actor.PuestoId = puesto;
                }
            }
        }
        var oficina = new OficinaAmbientalEnMemoria
        {
            Entorno = entorno,
            Escena = escena,
            Identidad = checkpoint?.Identidad ?? new(Guid.NewGuid(), entorno.OficinaId, entorno.AparienciaId, entorno.RevisionId),
            Actores = actores,
            Cuadros = cuadros,
            Generacion = Guid.NewGuid(),
            Secuencia = checkpoint?.Marca.Secuencia ?? 0,
            VersionPersistida = checkpoint?.Marca.Version ?? 0,
            InstanteSimulacion = checkpoint?.Marca.InstanteSimulacion ?? ahora,
            UltimoCheckpoint = checkpoint?.Marca.FechaPersistencia ?? ahora,
            UltimaLectura = ahora,
            ProximoPaso = ahora,
            Estado = EstadoOficinaEnAnfitrion.Recuperando,
            Objetos = incompatible ? [] : ProyeccionObjetosAmbientales.Obtener(escena, actores)
        };
        oficina.Observar(checkpoint?.UltimaObservacion ?? ahora);
        if (pendientes.Length > 0)
        {
            oficina.Observar(pendientes.Max(c => c.FechaRecepcion));
        }
        if (incompatible)
        {
            var cerrada = checkpoint! with
            {
                Marca = checkpoint.Marca with { Version = checkpoint.Marca.Version + 1, FechaPersistencia = ahora, Generacion = oficina.Generacion },
                FechaCierre = ahora,
                MotivoCierre = "CONTEXTO_CAMBIADO",
                Reservas = []
            };
            oficina.Pendiente = new(checkpoint.Marca.Version, cerrada,
                pendientes.Where(c => !InicioVigente(c, entorno)).Select(c => Rechazo(c, "CONTEXTO_CAMBIADO")).ToImmutableArray(), Retencion(entorno), entorno.Huella);
        }
        else if (checkpoint is not null)
        {
            var plan = new PlanificadorRecuperacionAmbiental().Preparar(checkpoint, contexto, pendientes, ahora, entorno.Configuracion, FormatoCheckpoint);
            if (plan.RevalidarReservas)
            {
                CancelarPorInterrupcion(oficina, ahora);
            }
            PrepararCheckpoint(oficina, [], ahora);
        }
        else
        {
            AplicarComandos(oficina, pendientes, reloj.GetUtcNow(), true);
        }
        return oficina;
    }

    public async Task PasoAsync(OficinaAmbientalEnMemoria oficina, CancellationToken ct)
    {
        if (oficina.Pendiente is not null)
        {
            if (oficina.PersistenciaPeriodica)
            {
                if (!await RevisarCheckpointPeriodicoAsync(oficina, ct))
                {
                    return;
                }
            }
            else
            {
                await ConfirmarAsync(oficina, ct);
            }
            if (oficina.Cerrada)
            {
                return;
            }
        }
        var ahora = reloj.GetUtcNow();
        var config = oficina.Entorno.Configuracion;
        if (ahora - oficina.UltimaObservacion >= TimeSpan.FromSeconds(oficina.Escena.Configuracion.DesconexionSegundos))
        {
            await CerrarAsync(oficina, "INACTIVIDAD", ct);
            return;
        }
        var actualizacion = await ConsumirLecturaAsync(oficina, ct);
        if (oficina.Cerrada)
        {
            return;
        }
        var pendientes = actualizacion?.Comandos ?? ImmutableArray<ComandoAmbiental>.Empty;
        if (pendientes.Length > 0)
        {
            if (oficina.Pendiente is not null)
            {
                oficina.Estado = EstadoOficinaEnAnfitrion.Persistiendo;
                await ConfirmarAsync(oficina, ct);
            }
            AplicarComandos(oficina, pendientes, reloj.GetUtcNow(), false);
            await ConfirmarAsync(oficina, ct);
            if (oficina.Cerrada)
            {
                return;
            }
        }
        ahora = reloj.GetUtcNow();
        IniciarLectura(oficina, ahora, ct);
        if (ahora - oficina.InstanteSimulacion >= TimeSpan.FromSeconds(oficina.Escena.Configuracion.ReservaSegundos))
        {
            CancelarPorInterrupcion(oficina, ahora);
        }
        oficina.Estado = oficina.ErrorCheckpoint is null && oficina.ErrorLectura is null
            ? EstadoOficinaEnAnfitrion.Simulando : EstadoOficinaEnAnfitrion.Degradada;
        oficina.Objetos = motor.Avanzar(oficina.Escena, oficina.Actores, ahora, oficina.Entorno.Agentes, oficina.PasosSinPublicar);
        oficina.PasosSinPublicar.RemoveAll(p => p.HoraServidor <= oficina.UltimaPublicacion
            || ahora - p.HoraServidor > TimeSpan.FromMilliseconds(config.HistorialCuadrosMilisegundos));
        oficina.InstanteSimulacion = ahora;
        if (oficina.Pendiente is null
            && ahora - oficina.UltimoCheckpoint >= TimeSpan.FromMilliseconds(config.IntervaloCheckpointMilisegundos))
        {
            PrepararCheckpoint(oficina, [], ahora, periodico: true);
            IniciarEscritura(oficina, ct);
        }
        if (ahora - oficina.UltimaPublicacion >= TimeSpan.FromMilliseconds(config.IntervaloPublicacionMilisegundos))
        {
            Publicar(oficina, ahora);
        }
        oficina.ProximoPaso = ahora.AddMilliseconds(config.IntervaloPlanificadorMilisegundos);
    }

    private void IniciarLectura(OficinaAmbientalEnMemoria oficina, DateTimeOffset ahora, CancellationToken ct)
    {
        if (oficina.LecturaEnCurso is not null || ahora < oficina.ProximaLectura)
        {
            return;
        }
        var aviso = oficina.TomarAvisoComandos();
        if (!aviso && ahora - oficina.UltimaLectura < TimeSpan.FromMilliseconds(oficina.Entorno.Configuracion.IntervaloEstadoAgentesMilisegundos))
        {
            return;
        }
        var id = oficina.Identidad.OficinaId;
        oficina.LecturaEnCurso = Task.Run(() => lector.LeerAsync(id, ct), ct);
    }

    private async Task<ActualizacionAmbiental?> ConsumirLecturaAsync(OficinaAmbientalEnMemoria oficina, CancellationToken ct)
    {
        if (oficina.LecturaEnCurso?.IsCompleted != true)
        {
            return null;
        }
        var lectura = oficina.LecturaEnCurso;
        oficina.LecturaEnCurso = null;
        ActualizacionAmbiental actualizacion;
        try
        {
            actualizacion = await lectura;
        }
        catch (Exception error) when (error is DomainConflictException or DomainValidationException)
        {
            await CerrarAsync(oficina, "CONFIGURACION_NO_DISPONIBLE", ct);
            return null;
        }
        catch (PersistenciaAmbientalPendienteException error) when (!ct.IsCancellationRequested)
        {
            var config = oficina.Entorno.Configuracion;
            oficina.ErrorLectura ??= error.Message;
            oficina.EsperaLectura = oficina.EsperaLectura == 0 ? config.ReintentoInicialMilisegundos
                : oficina.EsperaLectura >= config.ReintentoMaximoMilisegundos / config.FactorReintento
                    ? config.ReintentoMaximoMilisegundos : oficina.EsperaLectura * config.FactorReintento;
            oficina.ProximaLectura = reloj.GetUtcNow().AddMilliseconds((double)oficina.EsperaLectura);
            oficina.AvisarComandos();
            return null;
        }
        var actual = actualizacion.Entorno;
        if (actual.AparienciaId != oficina.Entorno.AparienciaId || actual.RevisionId != oficina.Entorno.RevisionId
            || actual.Huella != oficina.Entorno.Huella || actual.VersionConfiguracion != oficina.Entorno.VersionConfiguracion)
        {
            await CerrarAsync(oficina, "CONTEXTO_CAMBIADO", ct);
            return null;
        }
        oficina.Entorno = actual;
        oficina.UltimaLectura = reloj.GetUtcNow();
        oficina.ProximaLectura = default;
        oficina.EsperaLectura = 0;
        oficina.ErrorLectura = null;
        return actualizacion;
    }

    private void AplicarComandos(OficinaAmbientalEnMemoria oficina, ImmutableArray<ComandoAmbiental> pendientes,
        DateTimeOffset ahora, bool nueva)
    {
        oficina.PasosSinPublicar.Clear();
        var resoluciones = ImmutableArray.CreateBuilder<ResolucionComandoAmbiental>();
        var detener = false;
        foreach (var comando in pendientes)
        {
            var contexto = new ContextoRecuperacionAmbiental(oficina.Identidad.OficinaId, oficina.Entorno.RevisionId,
                oficina.Entorno.VersionConfiguracion, nueva ? null : oficina.Identidad.Id, nueva ? null : oficina.Generacion, detener);
            var causa = detener ? "SESION_CERRADA" : RecuperacionAmbiental.ValidarPendiente(comando, contexto);
            if (causa is not null)
            {
                resoluciones.Add(Rechazo(comando, causa));
                continue;
            }
            var anteriores = oficina.Actores.Select(a => JsonSerializer.Serialize(a)).ToArray();
            try
            {
                if (comando.Operacion is OperacionAmbiental.ORDENAR or OperacionAmbiental.CANCELAR_ACTIVIDAD)
                {
                    var orden = JsonSerializer.Deserialize<OrdenAmbiental>(comando.Parametros!, JsonWeb)
                        ?? throw new DomainValidationException("El comando requiere una orden ambiental.");
                    motor.Ordenar(oficina.Escena, oficina.Actores, orden with { Cancelar = comando.Operacion == OperacionAmbiental.CANCELAR_ACTIVIDAD }, ahora);
                }
                detener = comando.Operacion == OperacionAmbiental.DETENER;
                nueva = false;
                resoluciones.Add(new(comando.Id, null, null, JsonSerializer.Serialize(new
                {
                    sesionId = oficina.Identidad.Id,
                    revisionId = oficina.Identidad.RevisionId,
                    estado = detener ? "DETENIDA" : "ACTIVA"
                })));
            }
            catch (Exception error) when (error is DomainConflictException or DomainValidationException or JsonException)
            {
                oficina.Actores = anteriores.Select(a => JsonSerializer.Deserialize<ActorAmbiental>(a)!).ToList();
                foreach (var actor in oficina.Actores)
                {
                    actor.Politica = oficina.Escena.PoliticaPara(actor.InstanciaId);
                }
                resoluciones.Add(new(comando.Id, "ORDEN_NO_APLICABLE", error.Message, null));
            }
        }
        oficina.InstanteSimulacion = ahora;
        oficina.Objetos = ProyeccionObjetosAmbientales.Obtener(oficina.Escena, oficina.Actores);
        PrepararCheckpoint(oficina, resoluciones.ToImmutable(), ahora, detener ? "DETENCION_SOLICITADA" : null);
    }

    public async Task RechazarInicializacionAsync(Guid oficina, string detalle, CancellationToken ct)
    {
        var configuracion = (await configuraciones.LeerOficinaAsync(oficina, ct)).Configuracion
            ?? throw new DomainConflictException("Se necesita la configuracion conservada para resolver la retencion de comandos.");
        var retencion = TimeSpan.FromSeconds(configuracion.RetencionDetalleComandosSegundos);
        var pendientes = await comandos.PendientesOrdenadosAsync(oficina, ct);
        var checkpoint = await checkpoints.CargarAsync(oficina, ct);
        if (checkpoint is not null && checkpoint.Marca.Formato == FormatoCheckpoint)
        {
            var ahora = reloj.GetUtcNow();
            var cerrado = checkpoint with
            {
                Marca = checkpoint.Marca with { Version = checkpoint.Marca.Version + 1, FechaPersistencia = ahora },
                FechaCierre = ahora,
                MotivoCierre = detalle,
                Reservas = []
            };
            await checkpoints.ConfirmarAtomicoAsync(new(checkpoint.Marca.Version, cerrado,
                pendientes.Select(c => new ResolucionComandoAmbiental(c.Id, "INICIALIZACION_INVALIDA", detalle, null)).ToImmutableArray(),
                retencion, string.Empty), ct);
        }
        else
        {
            await comandos.RechazarAsync(oficina, pendientes.Select(c => c.Id).ToImmutableArray(),
                "INICIALIZACION_INVALIDA", detalle, retencion, reloj.GetUtcNow(), ct);
        }
    }

    public async Task GuardarParaReinicioAsync(OficinaAmbientalEnMemoria oficina, CancellationToken ct)
    {
        if (oficina.Pendiente is not null)
        {
            await ConfirmarAsync(oficina, ct);
        }
        if (!oficina.Cerrada)
        {
            PrepararCheckpoint(oficina, [], reloj.GetUtcNow());
            await ConfirmarAsync(oficina, ct);
        }
    }

    public async Task CerrarAsync(OficinaAmbientalEnMemoria oficina, string motivo, CancellationToken ct)
    {
        oficina.Estado = EstadoOficinaEnAnfitrion.Cerrando;
        if (oficina.Pendiente is not null)
        {
            await ConfirmarAsync(oficina, ct);
        }
        if (oficina.Cerrada)
        {
            return;
        }
        oficina.Estado = EstadoOficinaEnAnfitrion.Cerrando;
        var pendientes = await comandos.PendientesOrdenadosAsync(oficina.Identidad.OficinaId, ct);
        if (motivo == "CONTEXTO_CAMBIADO")
        {
            var actual = await entornos.LeerAsync(oficina.Identidad.OficinaId, ct);
            pendientes = pendientes.Where(c => !InicioVigente(c, actual)).ToImmutableArray();
        }
        PrepararCheckpoint(oficina, pendientes.Select(c => Rechazo(c, motivo)).ToImmutableArray(), reloj.GetUtcNow(), motivo);
        await ConfirmarAsync(oficina, ct);
    }

    public async Task ConciliarConflictoAsync(OficinaAmbientalEnMemoria oficina, string causaOriginal, CancellationToken ct)
    {
        if (oficina.EscrituraEnCurso is not null)
        {
            try
            {
                await ConfirmarAsync(oficina, ct);
            }
            catch (Exception error) when (error is DomainConflictException or DomainValidationException)
            {
            }
        }
        if (oficina.Pendiente is { } pendiente)
        {
            var confirmacion = await checkpoints.ConsultarConfirmacionAsync(oficina.Identidad.OficinaId, oficina.Identidad.Id,
                pendiente.Checkpoint.Marca.Version, pendiente.Checkpoint.Marca.Generacion, pendiente.Resoluciones.Select(r => r.ComandoId).ToImmutableArray(), ct);
            if (confirmacion is not null)
            {
                AceptarPersistencia(oficina, pendiente.Checkpoint);
                return;
            }
        }
        var guardado = await checkpoints.CargarAsync(oficina.Identidad.OficinaId, ct);
        var pendientes = await comandos.PendientesOrdenadosAsync(oficina.Identidad.OficinaId, ct);
        try
        {
            var actual = await entornos.LeerAsync(oficina.Identidad.OficinaId, ct);
            if (actual.RevisionId != oficina.Entorno.RevisionId
                || actual.VersionConfiguracion != oficina.Entorno.VersionConfiguracion
                || actual.Huella != oficina.Entorno.Huella)
            {
                pendientes = pendientes.Where(c => !InicioVigente(c, actual)).ToImmutableArray();
            }
        }
        catch (Exception error) when (error is DomainConflictException or DomainValidationException)
        {
        }
        if (guardado is not null)
        {
            var ahora = reloj.GetUtcNow();
            var cerrado = guardado with
            {
                Marca = guardado.Marca with { Version = guardado.Marca.Version + 1, FechaPersistencia = ahora },
                FechaCierre = ahora,
                MotivoCierre = causaOriginal,
                Reservas = []
            };
            oficina.PersistenciaPeriodica = false;
            oficina.EscrituraEnCurso = null;
            oficina.Pendiente = new(guardado.Marca.Version, cerrado,
                pendientes.Select(c => new ResolucionComandoAmbiental(c.Id, "CONFIRMACION_NO_APLICABLE", causaOriginal, null)).ToImmutableArray(), Retencion(oficina.Entorno), oficina.Entorno.Huella);
            oficina.ConfirmacionIncierta = false;
            await ConfirmarAsync(oficina, ct);
        }
        else
        {
            await comandos.RechazarAsync(oficina.Identidad.OficinaId, pendientes.Select(c => c.Id).ToImmutableArray(),
                "CONFIRMACION_NO_APLICABLE", causaOriginal, Retencion(oficina.Entorno), reloj.GetUtcNow(), ct);
            oficina.Pendiente = null;
            oficina.Cerrada = true;
        }
    }

    private void PrepararCheckpoint(OficinaAmbientalEnMemoria oficina, ImmutableArray<ResolucionComandoAmbiental> resoluciones,
        DateTimeOffset ahora, string? cierre = null, bool periodico = false)
    {
        ReglasRegistro.Requerir(oficina.Pendiente is null, "Confirma el checkpoint anterior antes de preparar otra escritura.");
        oficina.PersistenciaPeriodica = periodico;
        var marca = new MarcaCheckpointAmbiental(oficina.VersionPersistida + 1, FormatoCheckpoint,
            oficina.Secuencia, oficina.Generacion, oficina.InstanteSimulacion, ahora, oficina.Entorno.VersionConfiguracion);
        var sesion = new SesionAmbientalDurable(oficina.Identidad, marca, oficina.UltimaObservacion,
            cierre is null ? null : ahora, cierre);
        var reservas = cierre is not null ? [] : oficina.Actores.Where(a => a.ObjetoId.HasValue)
            .Select(a => new ReservaAmbientalDurable(Guid.NewGuid(), a.Id, a.ObjetoId!.Value, a.Grupo, 0,
                ahora.AddSeconds(oficina.Escena.Configuracion.ReservaSegundos), Guid.NewGuid())).ToArray();
        oficina.Pendiente = new(oficina.VersionPersistida, CapturaCheckpointAmbiental.Capturar(sesion, oficina.Actores, reservas, oficina.Entorno.Huella),
            resoluciones, Retencion(oficina.Entorno), oficina.Entorno.Huella);
        if (!periodico)
        {
            oficina.Estado = cierre is null ? EstadoOficinaEnAnfitrion.Persistiendo : EstadoOficinaEnAnfitrion.Cerrando;
        }
    }

    private void IniciarEscritura(OficinaAmbientalEnMemoria oficina, CancellationToken ct)
    {
        if (oficina.EscrituraEnCurso is not null)
        {
            return;
        }
        var conciliar = oficina.ConfirmacionIncierta;
        oficina.ConfirmacionIncierta = true;
        oficina.EscrituraEnCurso = confirmador.ConfirmarAsync(oficina.Pendiente!, conciliar, ct);
    }

    private async Task ConfirmarAsync(OficinaAmbientalEnMemoria oficina, CancellationToken ct)
    {
        var pendiente = oficina.Pendiente!;
        IniciarEscritura(oficina, ct);
        try
        {
            await oficina.EscrituraEnCurso!;
        }
        finally
        {
            oficina.EscrituraEnCurso = null;
        }
        AceptarPersistencia(oficina, pendiente.Checkpoint);
    }

    private async Task<bool> RevisarCheckpointPeriodicoAsync(OficinaAmbientalEnMemoria oficina, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var config = oficina.Entorno.Configuracion;
        if (oficina.EscrituraEnCurso is null && ahora >= oficina.ProximoIntentoCheckpoint)
        {
            IniciarEscritura(oficina, ct);
        }
        if (oficina.EscrituraEnCurso?.IsCompleted == true)
        {
            try
            {
                await ConfirmarAsync(oficina, ct);
            }
            catch (PersistenciaAmbientalPendienteException error)
            {
                oficina.ErrorCheckpoint ??= error.Message;
                oficina.EsperaCheckpoint = oficina.EsperaCheckpoint == 0 ? config.ReintentoInicialMilisegundos
                    : oficina.EsperaCheckpoint >= config.ReintentoMaximoMilisegundos / config.FactorReintento
                        ? config.ReintentoMaximoMilisegundos : oficina.EsperaCheckpoint * config.FactorReintento;
                oficina.ProximoIntentoCheckpoint = ahora.AddMilliseconds((double)oficina.EsperaCheckpoint);
            }
        }
        if (oficina.Pendiente is null
            && ahora - oficina.UltimoCheckpoint >= TimeSpan.FromMilliseconds(config.MaxAntiguedadCheckpointMilisegundos))
        {
            PrepararCheckpoint(oficina, [], ahora, periodico: true);
            IniciarEscritura(oficina, ct);
        }
        if (oficina.Pendiente is not null
            && ahora - oficina.UltimoCheckpoint >= TimeSpan.FromMilliseconds(config.MaxAntiguedadCheckpointMilisegundos))
        {
            oficina.Estado = EstadoOficinaEnAnfitrion.SuspendidaPorPersistencia;
            oficina.ProximoPaso = ahora.AddMilliseconds(config.IntervaloPlanificadorMilisegundos);
            return false;
        }
        return true;
    }

    private void AceptarPersistencia(OficinaAmbientalEnMemoria oficina, CheckpointAmbientalDurable checkpoint)
    {
        var periodico = oficina.PersistenciaPeriodica;
        oficina.VersionPersistida = checkpoint.Marca.Version;
        oficina.UltimoCheckpoint = checkpoint.Marca.FechaPersistencia;
        oficina.PersistenciaPeriodica = false;
        oficina.ErrorCheckpoint = null;
        oficina.EsperaCheckpoint = 0;
        oficina.ProximoIntentoCheckpoint = default;
        oficina.Pendiente = null;
        oficina.ConfirmacionIncierta = false;
        oficina.Cerrada = checkpoint.FechaCierre.HasValue;
        oficina.Motivo = checkpoint.MotivoCierre;
        if (oficina.Cerrada)
        {
            oficina.Actores = checkpoint.Actores.Select(a => JsonSerializer.Deserialize<ActorAmbiental>(a.EstadoJson)!).ToList();
            oficina.Objetos = [];
        }
        oficina.Estado = oficina.Cerrada ? EstadoOficinaEnAnfitrion.Cerrada : EstadoOficinaEnAnfitrion.Preparada;
        if (!oficina.Cerrada && !periodico)
        {
            Publicar(oficina, oficina.InstanteSimulacion);
        }
    }

    private static void Publicar(OficinaAmbientalEnMemoria oficina, DateTimeOffset ahora)
    {
        var cuadro = new CuadroAmbiental(oficina.Identidad.Id, oficina.Identidad.RevisionId,
            oficina.Cerrada ? "DETENIDA" : "ACTIVA", ahora, oficina.Actores.Select(a => a.CopiarCuadro()).ToArray(),
            oficina.Objetos, oficina.Entorno.Agentes, oficina.PasosSinPublicar.ToArray());
        oficina.Cuadros.Publicar(new(new(oficina.Generacion, ++oficina.Secuencia), ahora, JsonSerializer.Serialize(cuadro, JsonWeb)));
        oficina.UltimaPublicacion = ahora;
        oficina.PasosSinPublicar.Clear();
    }

    private void CancelarPorInterrupcion(OficinaAmbientalEnMemoria oficina, DateTimeOffset ahora)
    {
        oficina.PasosSinPublicar.Clear();
        foreach (var actor in oficina.Actores)
        {
            motor.Cancelar(actor, ahora, "Reserva vencida por interrupcion");
            actor.Actualizado = ahora;
        }
        oficina.InstanteSimulacion = ahora;
        oficina.Objetos = ProyeccionObjetosAmbientales.Obtener(oficina.Escena, oficina.Actores);
    }

    private static ResolucionComandoAmbiental Rechazo(ComandoAmbiental comando, string causa)
    {
        return new(comando.Id, causa, "El contexto ambiental ya no permite aplicar este comando.", null);
    }

    private static bool InicioVigente(ComandoAmbiental comando, EntornoAmbientalActual entorno)
    {
        return comando.Operacion == OperacionAmbiental.INICIAR
            && comando.RevisionEsperadaId == entorno.RevisionId
            && comando.VersionConfiguracionEsperada == entorno.VersionConfiguracion;
    }

    private static TimeSpan Retencion(EntornoAmbientalActual entorno)
    {
        return TimeSpan.FromSeconds(entorno.Configuracion.RetencionDetalleComandosSegundos);
    }
}
