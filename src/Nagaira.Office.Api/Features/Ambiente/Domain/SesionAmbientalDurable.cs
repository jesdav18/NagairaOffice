using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Domain;

public sealed record IdentidadSesionAmbiental(Guid Id, Guid OficinaId, Guid AparienciaId, Guid RevisionId);
public sealed record MarcaCheckpointAmbiental(long Version, int Formato, long Secuencia,
    Guid Generacion, DateTimeOffset InstanteSimulacion, DateTimeOffset FechaPersistencia,
    long VersionConfiguracion);

public sealed class SesionAmbientalDurable
{
    public IdentidadSesionAmbiental Identidad { get; }
    public MarcaCheckpointAmbiental Checkpoint { get; private set; }
    public DateTimeOffset? FechaUltimaObservacion { get; private set; }
    public DateTimeOffset? FechaCierre { get; private set; }
    public string? MotivoCierre { get; private set; }
    public bool Activa => FechaCierre is null;

    public SesionAmbientalDurable(IdentidadSesionAmbiental identidad, MarcaCheckpointAmbiental checkpoint,
        DateTimeOffset? observacion, DateTimeOffset? cierre, string? motivo)
    {
        ReglasRegistro.Requerir(identidad.Id != Guid.Empty && identidad.OficinaId != Guid.Empty
            && identidad.AparienciaId != Guid.Empty && identidad.RevisionId != Guid.Empty, "La identidad de la sesion no es valida.");
        ValidarMarca(checkpoint);
        ReglasRegistro.Requerir(cierre.HasValue ? !string.IsNullOrWhiteSpace(motivo) : motivo is null, "El cierre requiere fecha y causa.");
        Identidad = identidad;
        Checkpoint = checkpoint;
        FechaUltimaObservacion = observacion;
        FechaCierre = cierre;
        MotivoCierre = motivo;
    }

    public void ConfirmarCheckpoint(MarcaCheckpointAmbiental siguiente)
    {
        ValidarMarca(siguiente);
        ReglasRegistro.Requerir(Activa && siguiente.Version == checked(Checkpoint.Version + 1)
            && siguiente.Secuencia >= Checkpoint.Secuencia
            && siguiente.InstanteSimulacion >= Checkpoint.InstanteSimulacion
            && siguiente.FechaPersistencia >= Checkpoint.FechaPersistencia
            && siguiente.VersionConfiguracion == Checkpoint.VersionConfiguracion,
            "El checkpoint no continua la version y configuracion de la sesion.");
        Checkpoint = siguiente;
    }

    public void Observar(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Activa, "La sesion esta cerrada.");
        if (!FechaUltimaObservacion.HasValue || fecha > FechaUltimaObservacion.Value)
        {
            FechaUltimaObservacion = fecha;
        }
    }

    public void Cerrar(DateTimeOffset fecha, string motivo)
    {
        ReglasRegistro.Requerir(Activa && fecha >= Checkpoint.FechaPersistencia && !string.IsNullOrWhiteSpace(motivo), "El cierre no es valido.");
        FechaCierre = fecha;
        MotivoCierre = motivo;
    }

    private static void ValidarMarca(MarcaCheckpointAmbiental marca)
    {
        ReglasRegistro.Requerir(marca.Version > 0 && marca.Formato > 0 && marca.Secuencia >= 0
            && marca.Generacion != Guid.Empty && marca.VersionConfiguracion > 0,
            "La marca de checkpoint no es valida.");
    }
}
