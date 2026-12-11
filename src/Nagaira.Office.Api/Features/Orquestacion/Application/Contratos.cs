using Nagaira.Office.Features.Orquestacion.Domain;
namespace Nagaira.Office.Features.Orquestacion.Application;
public sealed record ConfigurarOrquestacion(Guid CoordinadorId, PoliticaOrquestacion Politica);
public sealed record CrearSolicitud(Guid Id, string Objetivo);
public sealed record EnviarDirecto(Guid Id, Guid AgenteId, string Texto);
public sealed record EnviarSeguimiento(Guid Id, string Texto);
public sealed record ResolverAprobacion(bool Aprobar, string Motivo);
public interface IOrquestacionRepository
{
    Task<object> Configuracion(Guid oficina, CancellationToken ct);
    Task Permisos(Guid oficina, Guid agente, string[] codigos, CancellationToken ct);
    Task Configurar(Guid oficina, ConfigurarOrquestacion datos, CancellationToken ct);
    Task<object> Crear(Guid oficina, Guid usuario, CrearSolicitud datos, CancellationToken ct);
    Task<object> Directo(Guid oficina, Guid usuario, EnviarDirecto datos, CancellationToken ct);
    Task<object> EnviarSeguimiento(Guid oficina, Guid usuario, Guid id, EnviarSeguimiento datos, CancellationToken ct);
    Task<object> Listar(Guid oficina, Guid usuario, CancellationToken ct);
    Task<object> ListarPagina(Guid oficina, Guid usuario, int pagina, CancellationToken ct);
    Task<object> Detalle(Guid oficina, Guid usuario, Guid id, CancellationToken ct);
    Task Controlar(Guid oficina, Guid usuario, Guid id, string accion, CancellationToken ct);
    Task Aprobar(Guid oficina, Guid usuario, Guid id, ResolverAprobacion decision, CancellationToken ct);
    Task<bool> Procesar(CancellationToken ct);
}
