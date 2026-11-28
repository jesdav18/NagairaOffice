using System.Data;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Router.Infrastructure.Persistence;

public sealed class CatalogoRepository(OfficeDbContext context, TimeProvider reloj)
{
    public async Task<int> SincronizarAsync(ConexionProveedor conexion, IReadOnlyList<ModeloDescubierto> descubiertos, CancellationToken cancellationToken)
    {
        await using var transaccion = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var modelos = await context.Set<Modelo>().IgnoreQueryFilters()
            .Where(item => item.ProveedorId == conexion.Credencial.ProveedorId).ToListAsync(cancellationToken);
        foreach (var descubierto in descubiertos.DistinctBy(item => item.Identificador))
        {
            var modelo = modelos.SingleOrDefault(item => item.Identificador == descubierto.Identificador);
            if (modelo is { Activo: false })
            {
                continue;
            }
            var datos = SincronizacionModelos.Combinar(conexion, descubierto, modelo, reloj.GetUtcNow());
            if (modelo is null)
            {
                modelo = Modelo.Crear(datos, reloj.GetUtcNow());
                context.Add(modelo);
                modelos.Add(modelo);
            }
            else
            {
                modelo.Actualizar(datos, reloj.GetUtcNow());
            }
            await SincronizarCapacidadesAsync(modelo, descubierto.Capacidades, conexion.Codigo, cancellationToken);
        }
        await context.SaveChangesAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return descubiertos.Select(item => item.Identificador).Distinct().Count();
    }

    private async Task SincronizarCapacidadesAsync(Modelo modelo, IReadOnlySet<string>? codigos, string origen, CancellationToken cancellationToken)
    {
        if (codigos is null)
        {
            return;
        }
        var relaciones = await context.Set<ModeloCapacidad>().Where(item => item.ModeloId == modelo.Id).ToListAsync(cancellationToken);
        var capacidades = await context.Set<Capacidad>().IgnoreQueryFilters().ToListAsync(cancellationToken);
        foreach (var relacion in relaciones.Where(item => item.OrigenDato == origen))
        {
            var codigo = capacidades.Single(item => item.Id == relacion.CapacidadId).Codigo;
            if (!codigos.Contains(codigo))
            {
                context.Remove(relacion);
            }
        }
        foreach (var codigo in codigos)
        {
            var capacidad = capacidades.SingleOrDefault(item => item.Codigo == codigo)
                ?? context.Set<Capacidad>().Local.SingleOrDefault(item => item.Codigo == codigo);
            if (capacidad is null)
            {
                capacidad = Capacidad.Crear(new CapacidadDatos(codigo, codigo, null), reloj.GetUtcNow());
                context.Add(capacidad);
                capacidades.Add(capacidad);
            }
            var relacion = relaciones.SingleOrDefault(item => item.CapacidadId == capacidad.Id);
            var datos = new ModeloCapacidadDatos(modelo.Id, capacidad.Id, origen, reloj.GetUtcNow());
            if (relacion is null)
            {
                context.Add(ModeloCapacidad.Crear(datos, reloj.GetUtcNow()));
            }
            else if (relacion.OrigenDato == origen)
            {
                relacion.Actualizar(datos, reloj.GetUtcNow());
            }
        }
    }
}
