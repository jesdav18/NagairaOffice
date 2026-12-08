using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;

public sealed class LecturaArtefactosAdaptador(OfficeDbContext db) : IAdaptadorHerramienta
{
    public bool PermiteRepetirLectura => true;

    public string Codigo => "NATIVO_ARTEFACTOS";

    public CotizacionHerramienta Validar(ContextoHerramienta contexto, string moneda)
    {
        ReglasRegistro.Requerir(contexto.Accion.ClaseEfecto == "LECTURA" && !contexto.Accion.RequiereEntorno
            && contexto.Recursos.Count > 0 && contexto.Recursos.All(r => r.Uso.ModoAcceso == "LECTURA"),
            "El adaptador de artefactos solo admite lectura de recursos autorizados.");
        using var parametros = JsonDocument.Parse(contexto.Parametros);
        ReglasRegistro.Requerir(!parametros.RootElement.EnumerateObject().Any(), "Los destinos se declaran como recursos, no como parametros.");
        foreach (var recurso in contexto.Recursos) Identificador(recurso.Recurso.Localizador);
        return new(0, moneda);
    }

    public async Task<ResultadoHerramienta> EjecutarAsync(ContextoHerramienta contexto, string claveIdempotencia, CancellationToken ct)
    {
        await using var consulta = new OfficeDbContext(new DbContextOptionsBuilder<OfficeDbContext>()
            .UseNpgsql(db.Database.GetConnectionString()).Options);
        var resultados = new List<object>();
        foreach (var recurso in contexto.Recursos)
        {
            var id = Identificador(recurso.Recurso.Localizador);
            var artefacto = await consulta.Set<Artefacto>().AsNoTracking().SingleAsync(x => x.Id == id && x.OficinaId == contexto.OficinaId, ct);
            ReglasRegistro.Requerir(artefacto.Ubicacion.StartsWith("json:", StringComparison.Ordinal),
                "Este adaptador solo lee artefactos JSON almacenados; no descarga ubicaciones externas.");
            using var contenido = JsonDocument.Parse(artefacto.Ubicacion[5..]);
            resultados.Add(new { recurso.Uso.Rol, recurso.Recurso.Id, contenido = contenido.RootElement.Clone() });
        }
        return new(JsonSerializer.Serialize(new { resultados }), 0);
    }

    private static Guid Identificador(string localizador)
    {
        ReglasRegistro.Requerir(localizador.StartsWith("artefacto:", StringComparison.Ordinal)
            && Guid.TryParse(localizador[10..], out _), "El recurso debe identificar un artefacto de esta oficina.");
        return Guid.Parse(localizador[10..]);
    }
}
