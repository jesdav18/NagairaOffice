using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure;

public sealed class DescubrimientoRepository(OfficeDbContext db, TimeProvider reloj) : IDescubrimientoRepository
{
    public async Task<ConexionHerramienta> ObtenerAsync(Guid oficina, Guid conexion, CancellationToken ct)
    {
        return await db.Set<ConexionHerramienta>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == conexion
            && x.OficinaId == oficina && x.Activo, ct) ?? throw new DomainValidationException("Conexion no disponible.");
    }

    public async Task RegistrarAsync(Guid oficina, Guid conexion, long revision, bool exito, CancellationToken ct)
    {
        var cantidad = await db.Set<ConexionHerramienta>().Where(x => x.OficinaId == oficina && x.Id == conexion
            && x.Revision == revision && x.Activo).ExecuteUpdateAsync(updates => updates
                .SetProperty(x => x.EstadoConexion, exito ? "VERIFICADA" : "ERROR")
                .SetProperty(x => x.FechaUltimaVerificacion, reloj.GetUtcNow())
                .SetProperty(x => x.FechaUltimoDescubrimiento, x => exito ? reloj.GetUtcNow() : x.FechaUltimoDescubrimiento), ct);
        ReglasRegistro.Requerir(cantidad == 1, "La conexion cambio durante el descubrimiento.");
    }
}
