using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;

namespace Nagaira.Office.Features.CapacidadesConfiguracion.Application;

public sealed record GuardarHerramientaConfiguracion(long Version, bool Activo, string Nombre, string? Descripcion,
    string Codigo, string Tipo, string Configuracion, Guid? ConexionId);

public sealed class GuardarCredencialConfiguracion
{
    public long Version { get; set; }
    public Guid? ProveedorId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string TipoCredencial { get; set; } = string.Empty;
    public string DestinoAutorizado { get; set; } = "{}";
    public string? Secreto { get; set; }
    public string? ReferenciaEntorno { get; set; }
    public DateTimeOffset? FechaExpiracion { get; set; }
    public bool Activo { get; set; } = true;
}

public sealed record GuardarPermisoConfiguracion(long Version, Guid AgenteId, Guid PermisoId,
    string NivelAutorizacion, Guid? HerramientaId, Guid? AccionHerramientaId, Guid? RecursoId,
    Guid? EntornoId, string Restricciones, DateTimeOffset? VigenteDesde, DateTimeOffset? VigenteHasta, bool Activo);

public sealed record GuardarAsignacion(Guid AgenteId, Guid HerramientaId, bool Activo);

public interface ICapacidadesConfiguracionRepository
{
    Task<Herramienta?> HerramientaAsync(Guid oficina, Guid id, CancellationToken ct);
    Task<ProveedorCredencial?> CredencialAsync(Guid oficina, Guid id, CancellationToken ct);
    Task<AgentePermiso?> PermisoAsync(Guid oficina, Guid id, CancellationToken ct);
    Task AgregarAsync<T>(T entidad, CancellationToken ct) where T : class;
    Task AsignarAsync(Guid oficina, GuardarAsignacion datos, DateTimeOffset fecha, CancellationToken ct);
    Task GuardarAsync(CancellationToken ct);
}
