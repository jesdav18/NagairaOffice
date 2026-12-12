using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Domain;

[JsonConverter(typeof(JsonStringEnumConverter<OperacionAmbiental>))]
public enum OperacionAmbiental
{
    INICIAR,
    ORDENAR,
    CANCELAR_ACTIVIDAD,
    DETENER
}
public enum EstadoComandoAmbiental
{
    PENDIENTE,
    CONFIRMADO,
    RECHAZADO
}

public sealed class ComandoAmbiental
{
    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public Guid ClaveIdempotencia { get; private set; }
    public long Orden { get; private set; }
    public Guid UsuarioId { get; private set; }
    public OperacionAmbiental Operacion { get; private set; }
    public Guid RevisionEsperadaId { get; private set; }
    public long VersionConfiguracionEsperada { get; private set; }
    public Guid? SesionEsperadaId { get; private set; }
    public Guid? GeneracionEsperada { get; private set; }
    public string? Parametros { get; private set; }
    public string HashSolicitud { get; private set; } = null!;
    public EstadoComandoAmbiental Estado { get; private set; }
    public Guid? SesionResultadoId { get; private set; }
    public long? VersionCheckpointResultado { get; private set; }
    public string? Resultado { get; private set; }
    public string? ErrorCodigo { get; private set; }
    public string? ErrorDetalle { get; private set; }
    public DateTimeOffset FechaRecepcion { get; private set; }
    public DateTimeOffset? FechaResolucion { get; private set; }
    public DateTimeOffset? FechaDepuracionProgramada { get; private set; }
    public DateTimeOffset? FechaDepuracion { get; private set; }

    private ComandoAmbiental()
    {
    }

    public static ComandoAmbiental Admitir(Guid id, Guid oficina, Guid clave, Guid usuario,
        OperacionAmbiental operacion, Guid revision, long versionConfiguracion, Guid? sesion,
        Guid? generacion, JsonElement parametros, string hash, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(id != Guid.Empty && oficina != Guid.Empty && clave != Guid.Empty
            && usuario != Guid.Empty && revision != Guid.Empty, "Los identificadores del comando son obligatorios.");
        ReglasRegistro.Requerir(Enum.IsDefined(operacion) && versionConfiguracion > 0, "El comando requiere una operacion y configuracion validas.");
        ReglasRegistro.Requerir(sesion.HasValue == generacion.HasValue
            && sesion != Guid.Empty && generacion != Guid.Empty
            && (operacion == OperacionAmbiental.INICIAR || sesion.HasValue), "El comando requiere una sesion y generacion coherentes.");
        ReglasRegistro.Requerir(parametros.ValueKind == JsonValueKind.Object, "Los parametros deben ser un objeto.");
        ReglasRegistro.Requerir(hash is not null && Regex.IsMatch(hash, "\\A[a-fA-F0-9]{64}\\z"), "La huella de la solicitud debe ser SHA256.");
        return new ComandoAmbiental
        {
            Id = id,
            OficinaId = oficina,
            ClaveIdempotencia = clave,
            UsuarioId = usuario,
            Operacion = operacion,
            RevisionEsperadaId = revision,
            VersionConfiguracionEsperada = versionConfiguracion,
            SesionEsperadaId = sesion,
            GeneracionEsperada = generacion,
            Parametros = parametros.GetRawText(),
            HashSolicitud = hash!.ToLowerInvariant(),
            Estado = EstadoComandoAmbiental.PENDIENTE,
            FechaRecepcion = fecha
        };
    }

    public void VerificarRepeticion(string hash)
    {
        if (!string.Equals(HashSolicitud, hash, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainConflictException("La clave de idempotencia ya corresponde a otra solicitud.");
        }
    }

    public void Confirmar(Guid sesion, long checkpoint, JsonElement resultado, DateTimeOffset fecha, TimeSpan retencion)
    {
        ReglasRegistro.Requerir(sesion != Guid.Empty && checkpoint > 0 && resultado.ValueKind == JsonValueKind.Object, "La confirmacion requiere un checkpoint y resultado validos.");
        Resolver(fecha, retencion);
        SesionResultadoId = sesion;
        VersionCheckpointResultado = checkpoint;
        Resultado = resultado.GetRawText();
        Estado = EstadoComandoAmbiental.CONFIRMADO;
    }

    public void Rechazar(string codigo, string? detalle, DateTimeOffset fecha, TimeSpan retencion)
    {
        ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(codigo), "Conserva la causa original del rechazo.");
        Resolver(fecha, retencion);
        ErrorCodigo = codigo;
        ErrorDetalle = detalle;
        Estado = EstadoComandoAmbiental.RECHAZADO;
    }

    private void Resolver(DateTimeOffset fecha, TimeSpan retencion)
    {
        ReglasRegistro.Requerir(Estado == EstadoComandoAmbiental.PENDIENTE, "El comando ya esta resuelto.");
        ReglasRegistro.Requerir(fecha >= FechaRecepcion && retencion > TimeSpan.Zero
            && retencion <= DateTimeOffset.MaxValue - fecha, "La fecha de resolucion o retencion no es valida.");
        FechaResolucion = fecha;
        FechaDepuracionProgramada = fecha + retencion;
    }

    public bool DepurarDetalle(DateTimeOffset fecha)
    {
        if (Estado == EstadoComandoAmbiental.PENDIENTE || FechaDepuracion.HasValue
            || !FechaDepuracionProgramada.HasValue || fecha < FechaDepuracionProgramada.Value)
        {
            return false;
        }
        Parametros = null;
        Resultado = null;
        ErrorDetalle = null;
        FechaDepuracion = fecha;
        return true;
    }
}
