using Nagaira.Office.Features.Ambiente.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public sealed record ConfiguracionOficinaAmbientalDto(long Version, long VersionGlobal,
    ConfiguracionAmbiente Ambiente, ConfiguracionRuntimeAmbiental? Configuracion,
    ConfiguracionRuntimeAmbiental? Plantilla, ConfiguracionAnfitrionAmbiental? Anfitrion);
public sealed record ConfiguracionGlobalAmbientalDto(long Version, ConfiguracionAmbiente Ambiente,
    ConfiguracionRuntimeAmbiental? Plantilla, ConfiguracionAnfitrionAmbiental? Anfitrion);
public sealed record AdministracionRuntimeAmbientalDto(bool EsquemaDisponible, bool Administrador,
    bool PuedeEditar, ConfiguracionOficinaAmbientalDto? Oficina, bool MotorHabilitado, bool AnfitrionPreparado);
public sealed record GuardarRuntimeOficinaDto(long Version, long VersionGlobal, ConfiguracionRuntimeAmbiental? Configuracion);
public sealed record GuardarRuntimeGlobalDto(long Version, ConfiguracionRuntimeAmbiental? Plantilla, ConfiguracionAnfitrionAmbiental? Anfitrion);

public interface IConfiguracionRuntimeAmbientalRepository
{
    Task<bool> EsquemaDisponibleAsync(CancellationToken ct);
    Task<ConfiguracionOficinaAmbientalDto> LeerOficinaAsync(Guid oficina, CancellationToken ct);
    Task<ConfiguracionGlobalAmbientalDto> LeerGlobalAsync(CancellationToken ct);
    Task GuardarOficinaAsync(Guid oficina, GuardarRuntimeOficinaDto datos, CancellationToken ct);
    Task GuardarGlobalAsync(GuardarRuntimeGlobalDto datos, CancellationToken ct);
}

public interface IConfiguracionRuntimeAmbientalService
{
    Task<AdministracionRuntimeAmbientalDto> LeerOficinaAsync(Guid oficina, CancellationToken ct);
    Task<ConfiguracionGlobalAmbientalDto> LeerGlobalAsync(CancellationToken ct);
    Task GuardarOficinaAsync(Guid oficina, GuardarRuntimeOficinaDto datos, CancellationToken ct);
    Task GuardarGlobalAsync(GuardarRuntimeGlobalDto datos, CancellationToken ct);
}
