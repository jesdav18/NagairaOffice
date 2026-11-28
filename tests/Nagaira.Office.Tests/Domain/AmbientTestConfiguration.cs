using Nagaira.Office.Features.Ambiente.Domain;
namespace Nagaira.Office.Tests.Domain;
internal static class AmbientTestConfiguration
{
    internal static readonly Guid Routine = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb");
    internal static PoliticaAmbiental Policy => new() {
        EstrategiaSeleccion="ALEATORIA", PriorizarTrabajo=true,RegresarAlPuesto=true,AsignarPuestoAutomaticamente=true,VolverAlOrigen=true,
        PausaEntreActividadesSegundos=1,EsperaLugarSegundos=45,MargenActividadSegundos=120,LimiteSalidaSegundos=30,ReintentoTrabajoSegundos=4,
        MaximoCandidatos=12,PermitirPaseos=true,IntentosPaseo=8,AlcancePaseo=3,PasoMuestreoPaseo=.25,EsperaPaseoSegundos=8,
        Actividades=[new(Routine,0,1,true)],Reacciones=[new("COMPLETADA","celebrate",3),new("FALLIDA","error",3)]
    };
    internal static EscenaAmbiental Scene(string json) => new(json) { Politica=Policy,Configuracion=new(30,15,45) };
}
