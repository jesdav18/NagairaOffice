using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;
using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task<(long Limite, IReadOnlyList<CapacidadContextoModelo> Configuraciones)>
        CapacidadContexto(Guid agente, PoliticaOrquestacion politica, CancellationToken ct)
    {
        var politicaId = await (from responsable in db.Set<Agente>()
            join oficina in db.Set<Oficina>() on responsable.OficinaId equals oficina.Id
            where responsable.Id == agente
            select responsable.PoliticaEnrutamientoId ?? oficina.PoliticaEnrutamientoId)
            .SingleAsync(ct);
        var estrategia = await db.Set<PoliticaEnrutamiento>().AsNoTracking()
            .Where(enrutamiento => enrutamiento.Id == politicaId)
            .Select(enrutamiento => enrutamiento.Estrategia).SingleOrDefaultAsync(ct);
        Exigir(estrategia is not null, "No existe una politica de enrutamiento activa para este agente.");
        var modelos = await (from asignacion in db.Set<AgenteModelo>()
            join responsable in db.Set<Agente>() on asignacion.AgenteId equals responsable.Id
            join modelo in db.Set<Modelo>() on asignacion.ModeloId equals modelo.Id
            join proveedor in db.Set<Proveedor>() on modelo.ProveedorId equals proveedor.Id
            where asignacion.AgenteId == agente && asignacion.Activo && modelo.Activo && proveedor.Activo
                && db.Set<ProveedorCredencial>().Any(credencial => credencial.OficinaId == responsable.OficinaId
                    && credencial.ProveedorId == proveedor.Id && credencial.Activo
                    && (credencial.FechaExpiracion == null || credencial.FechaExpiracion > DateTimeOffset.UtcNow))
                && (from relacion in db.Set<ModeloCapacidad>()
                    join capacidad in db.Set<Capacidad>() on relacion.CapacidadId equals capacidad.Id
                    where relacion.ModeloId == modelo.Id && capacidad.Codigo == "TEXTO"
                    select relacion.ModeloId).Any()
            select new
            {
                modelo.VentanaContexto, modelo.MaxTokensSalida, modelo.ConfiguracionRuntime, modelo.CalidadEstimada,
                modelo.CostoEntrada, modelo.CostoSalida, modelo.UnidadPrecioTokens, modelo.Moneda
            })
            .AsNoTracking().ToArrayAsync(ct);
        var limite = (long)(politica.MaxTokensContexto ?? politica.MaxTokensTotalesPorSolicitud);
        var configuraciones = modelos.Where(modelo => SeleccionModelo.AdmiteDatos(estrategia!,
                modelo.CalidadEstimada, modelo.CostoEntrada, modelo.CostoSalida,
                modelo.UnidadPrecioTokens, modelo.Moneda, opcionesRouter?.Value.MonedaComparacion ?? string.Empty))
            .Select(modelo => new
            {
                Modelo = modelo,
                Runtime = ConfiguracionRuntimeModelo.Leer(modelo.ConfiguracionRuntime) ?? new ConfiguracionRuntimeModelo()
            })
            .Where(opcion => opcion.Runtime.GeneracionAdaptativa is not null
                || opcion.Modelo.MaxTokensSalida is null
                || opcion.Modelo.MaxTokensSalida >= politica.MaxTokensSalidaPorLlamada)
            .Select(opcion => new CapacidadContextoModelo(
                opcion.Modelo.VentanaContexto.HasValue
                    ? Math.Min(limite, opcion.Modelo.VentanaContexto.Value
                        - Math.Min(politica.MaxTokensSalidaPorLlamada,
                            opcion.Modelo.MaxTokensSalida ?? politica.MaxTokensSalidaPorLlamada))
                    : limite,
                opcion.Runtime))
            .Where(capacidad => capacidad.Limite > 0).Distinct().ToArray();
        Exigir(configuraciones.Length > 0,
            "No hay modelos de texto autorizados con credenciales vigentes, datos de seleccion y ventana disponible para la entrada.");
        return (limite, configuraciones);
    }
}
