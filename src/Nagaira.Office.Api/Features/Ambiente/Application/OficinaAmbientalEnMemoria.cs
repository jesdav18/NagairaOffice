using System.Collections.Immutable;
using Nagaira.Office.Features.Ambiente.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public sealed class OficinaAmbientalEnMemoria
{
    private long observacion;
    private int revisarComandos = 1;
    public required EntornoAmbientalActual Entorno { get; set; }
    public required EscenaAmbiental Escena { get; init; }
    public required IdentidadSesionAmbiental Identidad { get; init; }
    public required List<ActorAmbiental> Actores { get; set; }
    public required ICuadrosAmbientalesEnMemoria Cuadros { get; init; }
    public required Guid Generacion { get; init; }
    public long Secuencia { get; set; }
    public long VersionPersistida { get; set; }
    public DateTimeOffset InstanteSimulacion { get; set; }
    public DateTimeOffset UltimoCheckpoint { get; set; }
    public DateTimeOffset UltimaLectura { get; set; }
    public Task<ActualizacionAmbiental>? LecturaEnCurso { get; set; }
    public DateTimeOffset ProximaLectura { get; set; }
    public decimal EsperaLectura { get; set; }
    public string? ErrorLectura { get; set; }
    public List<PasoAmbiental> PasosSinPublicar { get; } = [];
    public DateTimeOffset UltimaPublicacion { get; set; }
    public DateTimeOffset ProximoPaso { get; set; }
    public decimal EsperaReintento { get; set; }
    public EscrituraCheckpointAmbiental? Pendiente { get; set; }
    public bool ConfirmacionIncierta { get; set; }
    public bool PersistenciaPeriodica { get; set; }
    public Task? EscrituraEnCurso { get; set; }
    public DateTimeOffset ProximoIntentoCheckpoint { get; set; }
    public decimal EsperaCheckpoint { get; set; }
    public string? ErrorCheckpoint { get; set; }
    public bool Cerrada { get; set; }
    public string? Motivo { get; set; }
    public string? ErrorOriginal { get; set; }
    public EstadoOficinaEnAnfitrion Estado { get; set; }
    public IReadOnlyList<ObjetoAnimado> Objetos { get; set; } = [];
    public DateTimeOffset UltimaObservacion => new(Interlocked.Read(ref observacion), TimeSpan.Zero);

    public void AvisarComandos()
    {
        Interlocked.Exchange(ref revisarComandos, 1);
    }

    public bool TomarAvisoComandos()
    {
        return Interlocked.Exchange(ref revisarComandos, 0) == 1;
    }

    public void Observar(DateTimeOffset ahora)
    {
        var valor = ahora.UtcTicks;
        while (true)
        {
            var anterior = Interlocked.Read(ref observacion);
            if (valor <= anterior || Interlocked.CompareExchange(ref observacion, valor, anterior) == anterior)
            {
                return;
            }
        }
    }
}
