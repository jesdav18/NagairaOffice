using System.Text.Json;

namespace Nagaira.Office.Features.Ambiente.Domain;

public sealed record Punto(double X, double Y, double Z)
{
    public double Distancia(Punto b) => Math.Sqrt((X - b.X) * (X - b.X) + (Z - b.Z) * (Z - b.Z));
    public static Punto Leer(JsonElement e) => new(e[0].GetDouble(), e[1].GetDouble(), e[2].GetDouble());
}
public sealed class ActorAmbiental
{
    [System.Text.Json.Serialization.JsonIgnore]
    public PoliticaAmbiental Politica { get; set; } = null!;
    public ActorAmbiental CopiarCuadro() { var copy = (ActorAmbiental)MemberwiseClone(); copy.Ruta = []; return copy; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InstanciaId { get; set; }
    public Guid? AgenteId { get; set; }
    public Guid? PuestoId { get; set; }
    public Guid? DestinoPasoId { get; set; }
    public bool LlevaTaza { get; set; }
    public string Nombre { get; set; } = "";
    public Punto Posicion { get; set; } = new(0, 0, 0);
    public double Orientacion { get; set; }
    public string Clip { get; set; } = "";
    public string Estado { get; set; } = "EN_REPOSO";
    public string Detalle { get; set; } = "";
    public List<Punto> Ruta { get; set; } = [];
    public Guid? ObjetoId { get; set; }
    public Guid? AccionId { get; set; }
    public string Grupo { get; set; } = "";
    public int Paso { get; set; } = -1;
    public DateTimeOffset Hasta { get; set; }
    public DateTimeOffset Actualizado { get; set; }
    public DateTimeOffset Limite { get; set; }
    public bool Abierto { get; set; }
    public string ClipObjeto { get; set; } = "";
    public bool Autonomo { get; set; } = true;
    public double Radio { get; set; } = .25;
    public double Velocidad { get; set; } = 1;
    public string Reposo { get; set; } = "";
    public string Caminar { get; set; } = "";
    public bool Bucle { get; set; } = true;
    public bool Oculto { get; set; }
    public double DesplazamientoY { get; set; }
    public Punto? Aproximacion { get; set; }
    public bool Saliendo { get; set; }
    public bool Regresar { get; set; }
    public Punto? Origen { get; set; }
    public bool VolverInicio { get; set; }
    public Guid? EsperaObjeto { get; set; }
    public Guid? EsperaAccion { get; set; }
    public DateTimeOffset EsperaHasta { get; set; }
    public Guid? UltimaEjecucion { get; set; }
    public string? UltimoEstadoAgente { get; set; }
}
public sealed record ObjetoAnimado(Guid InstanciaId, string Clip, bool Abierto, string? DeviceMode = null);
public sealed record EstadoAgente(Guid Id, string Nombre, Guid? EjecucionId, string? Estado, DateTimeOffset? FechaHoraInicio);
public sealed record PasoAmbiental(DateTimeOffset HoraServidor, IReadOnlyList<ActorAmbiental> Actores, IReadOnlyList<ObjetoAnimado> Objetos);
public sealed record CuadroAmbiental(Guid SesionId, Guid RevisionId, string Estado, DateTimeOffset HoraServidor, IReadOnlyList<ActorAmbiental> Actores, IReadOnlyList<ObjetoAnimado> Objetos, IReadOnlyList<EstadoAgente> Agentes, IReadOnlyList<PasoAmbiental>? Secuencia = null);
public sealed record OrdenAmbiental(Guid PersonajeId, Guid? ObjetoId, Guid? AccionId, bool Cancelar = false);

public sealed class EscenaAmbiental
{
    public PoliticaAmbiental Politica { get; init; } = null!;
    public ConfiguracionAmbiente Configuracion { get; init; } = null!;
    public Dictionary<Guid, PoliticaAmbiental> Politicas { get; init; } = [];
    public PoliticaAmbiental PoliticaPara(Guid instance) => Politicas.GetValueOrDefault(instance) ?? Politica;
    public JsonElement Documento { get; }
    public Dictionary<Guid, JsonElement> Instancias { get; }
    public Dictionary<string, JsonElement> Recursos { get; }
    public EscenaAmbiental(string json)
    {
        using var parsed = JsonDocument.Parse(json);
        if (parsed.RootElement.TryGetProperty("policy", out var policy)) Politica = policy.Deserialize<PoliticaAmbiental>()!;
        if (parsed.RootElement.TryGetProperty("environment", out var environment)) Configuracion = environment.Deserialize<ConfiguracionAmbiente>()!;
        if (parsed.RootElement.TryGetProperty("policies", out var policies)) Politicas = policies.Deserialize<Dictionary<Guid, PoliticaAmbiental>>()!;
        Documento = parsed.RootElement.GetProperty("document").Clone();
        Instancias = Documento.GetProperty("instances").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetGuid(), i => i);
        Recursos = parsed.RootElement.GetProperty("resources").EnumerateArray().ToDictionary(r => r.GetProperty("id").GetString()!, r => r.Clone());
    }
    public JsonElement Recurso(JsonElement instance) => Recursos[instance.GetProperty("resource").GetString()!];
    public bool Personaje(JsonElement instance) => Recurso(instance).TryGetProperty("type", out var t) && t.GetString() == "PERSONAJE";
    public Punto Local(JsonElement instance, Punto point)
    {
        var origin = Punto.Leer(instance.GetProperty("position")); var pivot = Punto.Leer(Recurso(instance).GetProperty("pivot"));
        var scale = instance.GetProperty("scale").GetDouble(); var angle = instance.GetProperty("rotation").GetDouble() * Math.PI / 180;
        var x = (point.X - pivot.X) * scale; var z = (point.Z - pivot.Z) * scale;
        return new(origin.X + x * Math.Cos(angle) + z * Math.Sin(angle), origin.Y + (point.Y - pivot.Y) * scale, origin.Z - x * Math.Sin(angle) + z * Math.Cos(angle));
    }
}
