using System.Collections.Immutable;
using System.Text;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class BuzonCuadrosAmbientales : ICuadrosAmbientalesEnMemoria
{
    private readonly object sincronizacion = new();
    private readonly Queue<(PublicacionAmbiental Cuadro, long Bytes)> cuadros = new();
    private readonly ConfiguracionRuntimeAmbiental configuracion;
    private long bytes;

    public BuzonCuadrosAmbientales(ConfiguracionRuntimeAmbiental configuracion)
    {
        configuracion.Validar();
        this.configuracion = configuracion;
    }

    public void Publicar(PublicacionAmbiental cuadro)
    {
        ReglasRegistro.Requerir(cuadro.Cursor.Generacion != Guid.Empty && cuadro.Cursor.Secuencia >= 0, "El cursor no es valido.");
        var tamano = Encoding.UTF8.GetByteCount(cuadro.CuadroJson);
        ReglasRegistro.Requerir(tamano <= configuracion.MaxBytesCuadros, "El cuadro supera la memoria configurada.");
        lock (sincronizacion)
        {
            if (cuadros.TryPeek(out var primero) && primero.Cuadro.Cursor.Generacion != cuadro.Cursor.Generacion)
            {
                cuadros.Clear();
                bytes = 0;
            }
            if (cuadros.Count > 0)
            {
                var ultimo = cuadros.Last().Cuadro;
                ReglasRegistro.Requerir(cuadro.Cursor.Secuencia > ultimo.Cursor.Secuencia
                    && cuadro.InstanteSimulacion >= ultimo.InstanteSimulacion, "Los cuadros deben publicarse en orden temporal.");
            }
            cuadros.Enqueue((cuadro, tamano));
            bytes += tamano;
            while (cuadros.Count > configuracion.MaxCuadrosRetenidos || bytes > configuracion.MaxBytesCuadros
                || cuadro.InstanteSimulacion - cuadros.Peek().Cuadro.InstanteSimulacion > TimeSpan.FromMilliseconds(configuracion.HistorialCuadrosMilisegundos))
            {
                bytes -= cuadros.Dequeue().Bytes;
            }
        }
    }

    public LecturaAmbiental Leer(CursorAmbiental? cursor)
    {
        lock (sincronizacion)
        {
            if (!cuadros.TryPeek(out var primero))
            {
                return new(false, []);
            }
            var ultimo = cuadros.Last().Cuadro.Cursor;
            var resincronizar = cursor is null || cursor.Generacion != primero.Cuadro.Cursor.Generacion
                || cursor.Secuencia < primero.Cuadro.Cursor.Secuencia - 1 || cursor.Secuencia > ultimo.Secuencia;
            return new(resincronizar, cuadros.Where(c => resincronizar || c.Cuadro.Cursor.Secuencia > cursor!.Secuencia)
                .Select(c => c.Cuadro).ToImmutableArray());
        }
    }
}
