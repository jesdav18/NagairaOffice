namespace Nagaira.Office.Features.Ambiente.Domain;

public sealed class PoliticaAmbiental
{
    public Guid Id { get; init; }
    public string EstrategiaSeleccion { get; init; } = "";
    public bool PriorizarTrabajo { get; init; }
    public bool RegresarAlPuesto { get; init; }
    public bool AsignarPuestoAutomaticamente { get; init; }
    public bool VolverAlOrigen { get; init; }
    public double PausaEntreActividadesSegundos { get; init; }
    public double EsperaLugarSegundos { get; init; }
    public double MargenActividadSegundos { get; init; }
    public double LimiteSalidaSegundos { get; init; }
    public double ReintentoTrabajoSegundos { get; init; }
    public int MaximoCandidatos { get; init; }
    public bool PermitirPaseos { get; init; }
    public int IntentosPaseo { get; init; }
    public double AlcancePaseo { get; init; }
    public double PasoMuestreoPaseo { get; init; }
    public double EsperaPaseoSegundos { get; init; }
    public List<ActividadPerfil> Actividades { get; init; } = [];
    public List<ReaccionPerfil> Reacciones { get; init; } = [];
}
public sealed record ActividadPerfil(Guid RutinaId, int Prioridad, double PesoSeleccion, bool Habilitada);
public sealed record ReaccionPerfil(string Evento, string Animacion, double DuracionSegundos);
public sealed record ConfiguracionAmbiente(int MaximoPersonajes, double ReservaSegundos, double DesconexionSegundos);
