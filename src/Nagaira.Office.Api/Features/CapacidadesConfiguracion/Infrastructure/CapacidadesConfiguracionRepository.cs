using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Features.CapacidadesConfiguracion.Application;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;

namespace Nagaira.Office.Features.CapacidadesConfiguracion.Infrastructure;

public sealed class CapacidadesConfiguracionRepository(OfficeDbContext db) : ICapacidadesConfiguracionRepository
{
    public Task<Herramienta?> HerramientaAsync(Guid oficina, Guid id, CancellationToken ct)
    {
        return db.Set<Herramienta>().IgnoreQueryFilters().SingleOrDefaultAsync(x => x.OficinaId == oficina && x.Id == id, ct);
    }

    public Task<ProveedorCredencial?> CredencialAsync(Guid oficina, Guid id, CancellationToken ct)
    {
        return db.Set<ProveedorCredencial>().IgnoreQueryFilters().SingleOrDefaultAsync(x => x.OficinaId == oficina && x.Id == id, ct);
    }

    public Task<AgentePermiso?> PermisoAsync(Guid oficina, Guid id, CancellationToken ct)
    {
        return db.Set<AgentePermiso>().SingleOrDefaultAsync(x => x.OficinaId == oficina && x.Id == id, ct);
    }

    public async Task AgregarAsync<T>(T entidad, CancellationToken ct) where T : class
    {
        await db.Set<T>().AddAsync(entidad, ct);
    }

    public async Task AsignarAsync(Guid oficina, GuardarAsignacion datos, DateTimeOffset fecha, CancellationToken ct)
    {
        var entidad = await db.Set<AgenteHerramienta>().IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.AgenteId == datos.AgenteId && x.HerramientaId == datos.HerramientaId, ct);
        if (entidad is null)
        {
            if (datos.Activo)
            {
                db.Add(AgenteHerramienta.Crear(new(oficina, datos.AgenteId, datos.HerramientaId), fecha));
            }
            return;
        }
        entidad.ConfigurarDisponibilidad(datos.Activo, fecha);
    }

    public async Task GuardarAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
    }
}
