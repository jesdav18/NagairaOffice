using System.Text.Json;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public sealed class RuntimeAmbientalAppService(IAnfitrionAmbiental anfitrion, IAccesoCatalogo acceso,
    IEntornoAmbientalRepository entornos, ICheckpointAmbientalRepository checkpoints,
    IComandosAmbientalesRepository comandos, TimeProvider reloj) : IRuntimeAmbientalAppService
{
    public bool Habilitado => anfitrion.Habilitado;

    public async Task<ContextoComandoAmbientalDto> ContextoAsync(Guid oficina, CancellationToken ct)
    {
        ExigirPreparado();
        await acceso.ExigirAsync(oficina, false, ct);
        var entorno = await entornos.LeerContextoAsync(oficina, ct);
        var sesion = await checkpoints.CargarAsync(oficina, ct);
        return new(entorno.RevisionId, entorno.VersionConfiguracion, sesion?.Identidad.Id,
            sesion?.Marca.Generacion, entorno.Configuracion.IntervaloSondeoMilisegundos,
            entorno.Configuracion.HistorialCuadrosMilisegundos, entorno.Configuracion.MaxCuadrosRetenidos,
            entorno.Configuracion.IntervaloPublicacionMilisegundos, entorno.Configuracion.Reproduccion);
    }

    public async Task<CuadrosAmbientalesDto> CuadrosAsync(Guid oficina, CursorAmbiental? cursor, CancellationToken ct)
    {
        if (!Habilitado)
        {
            ExigirPreparado();
        }
        await acceso.ExigirAsync(oficina, false, ct);
        return anfitrion.Consultar(oficina, cursor);
    }

    public async Task<EstadoComandoAmbientalDto> EnviarAsync(Guid oficina, Guid usuario, EnviarComandoAmbientalDto datos, CancellationToken ct)
    {
        ExigirPreparado();
        await acceso.ExigirAsync(oficina, true, ct);
        var hash = HuellaAmbiental.Calcular(JsonSerializer.Serialize(new { oficina, usuario, datos }));
        var comando = ComandoAmbiental.Admitir(Guid.NewGuid(), oficina, datos.ClaveIdempotencia, usuario, datos.Operacion,
            datos.RevisionId, datos.VersionConfiguracion, datos.SesionId, datos.Generacion, datos.Parametros, hash, reloj.GetUtcNow());
        var resultado = await comandos.AdmitirIdempotenteAsync(comando, ct);
        if (resultado.Estado == EstadoComandoAmbiental.PENDIENTE)
        {
            anfitrion.Despertar(oficina);
        }
        return Mapear(resultado);
    }

    public async Task<EstadoComandoAmbientalDto> ComandoAsync(Guid oficina, Guid clave, CancellationToken ct)
    {
        ExigirPreparado();
        await acceso.ExigirAsync(oficina, false, ct);
        var comando = await comandos.BuscarAsync(oficina, clave, ct)
            ?? throw new DomainConflictException("La clave de comando no esta registrada. Reenvie la misma clave y contenido para conciliar.");
        return Mapear(comando);
    }

    private static EstadoComandoAmbientalDto Mapear(ComandoAmbiental comando)
    {
        return new(comando.Id, comando.ClaveIdempotencia, comando.Estado.ToString(), comando.ErrorCodigo,
            comando.ErrorDetalle, comando.Resultado is null ? null : JsonSerializer.Deserialize<JsonElement>(comando.Resultado),
            comando.FechaDepuracion.HasValue);
    }

    private void ExigirPreparado()
    {
        if (anfitrion.Habilitado && !anfitrion.Preparado)
        {
            anfitrion.ReintentarPreparacion();
            throw new AmbienteNoDisponibleException();
        }
        if (!anfitrion.Habilitado)
        {
            throw new DomainConflictException("El anfitrion ambiental no esta habilitado o no completo su recuperacion.");
        }
    }
}
