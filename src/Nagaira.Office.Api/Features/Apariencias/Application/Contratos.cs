using System.Text.Json;

namespace Nagaira.Office.Features.Apariencias.Application;

public sealed record CambiarNombreOficinaDto(string Nombre);
public sealed record AparienciaDto(Guid Id, Guid OficinaId, string Nombre, Guid? RevisionActualId);
public sealed record RevisionDto(Guid Id, int Numero, DateTimeOffset FechaCreacion);
public sealed record EstadoAparienciasDto(Guid? SeleccionadaId, IReadOnlyList<AparienciaDto> Apariencias);
public sealed record GuardarAparienciaDto(Guid? Id, Guid? RevisionEsperadaId, string Nombre, JsonElement Documento);
public sealed record SeleccionarAparienciaDto(Guid Id, Guid? SeleccionEsperadaId);
public sealed record RevisionGuardada(Guid Id, Guid AparienciaId, int Numero, string DocumentoJson, DateTimeOffset FechaCreacion);
public sealed record CargarAparienciaDto(AparienciaDto Apariencia, RevisionDto Revision, JsonElement Documento, IReadOnlyList<JsonElement> Recursos);
public sealed record RecursoEscena(string Id, string Tipo, JsonElement Metadatos, string[] Clips);

public interface IAparienciasRepository
{
    Task EliminarAsync(Guid oficina, Guid id, CancellationToken ct);
    Task CambiarNombreAsync(Guid oficina, string nombre, CancellationToken ct);
    Task<EstadoAparienciasDto> ListarAsync(Guid oficina, CancellationToken ct);
    Task<AparienciaDto> ObtenerAsync(Guid oficina, Guid id, CancellationToken ct);
    Task<IReadOnlyList<RevisionDto>> RevisionesAsync(Guid id, CancellationToken ct);
    Task<RevisionGuardada> RevisionAsync(Guid apariencia, Guid? revision, CancellationToken ct);
    Task<CargarAparienciaDto> GuardarAsync(Guid oficina, GuardarAparienciaDto datos, IReadOnlyList<RecursoEscena> recursos, CancellationToken ct);
    Task SeleccionarAsync(Guid oficina, SeleccionarAparienciaDto datos, CancellationToken ct);
}
public interface IRecursosApariencia
{
    Task<IReadOnlyList<RecursoEscena>> ResolverAsync(Guid oficina, IReadOnlySet<string> ids, CancellationToken ct);
}
public interface IAparienciasAppService
{
    Task EliminarAsync(Guid oficina, Guid id, CancellationToken ct);
    Task CambiarNombreAsync(Guid oficina, string nombre, CancellationToken ct);
    Task<EstadoAparienciasDto> ListarAsync(Guid oficina, CancellationToken ct);
    Task<IReadOnlyList<RevisionDto>> RevisionesAsync(Guid oficina, Guid id, CancellationToken ct);
    Task<CargarAparienciaDto> CargarAsync(Guid oficina, Guid id, Guid? revision, CancellationToken ct);
    Task<CargarAparienciaDto> GuardarAsync(Guid oficina, GuardarAparienciaDto datos, CancellationToken ct);
    Task SeleccionarAsync(Guid oficina, SeleccionarAparienciaDto datos, CancellationToken ct);
}
