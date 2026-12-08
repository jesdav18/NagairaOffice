using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.EjecucionAislada.Application;

public interface ITransporteGit
{
    Task<RespuestaGit> EnviarAsync(PlanDocker plan, PeticionGit peticion, CancellationToken ct);
}

public sealed class TransporteGit(ITransporteBinario transporte) : ITransporteGit
{
    public async Task<RespuestaGit> EnviarAsync(PlanDocker plan, PeticionGit peticion, CancellationToken ct)
    {
        ReglasRegistro.Requerir(plan.Operacion.Operacion is "git_clonar" or "git_actualizar" or "git_publicar",
            "La operacion no habilita el transporte Git.");
        ReglasRegistro.Requerir(plan.Repositorios.Count(x => x.Id == peticion.RepositorioId) == 1,
            "Repositorio Git no autorizado.");
        var recurso = plan.Repositorios.Single(x => x.Id == peticion.RepositorioId);
        var publicacion = plan.Operacion.Operacion == "git_publicar";
        var servicio = publicacion ? "git-receive-pack" : "git-upload-pack";
        ReglasRegistro.Requerir(!publicacion || recurso.Escritura, "Publicacion Git no autorizada.");
        ReglasRegistro.Requerir(peticion.Metodo == "GET" && peticion.Ruta == "/info/refs?service=" + servicio
            || peticion.Metodo == "POST" && peticion.Ruta == "/" + servicio, "Ruta o servicio Git no autorizado.");
        ReglasRegistro.Requerir(peticion.Cuerpo.Length <= plan.Configuracion.MaxBytesGit * 4L / 3 + 4, "Peticion Git excesiva.");
        var cuerpo = Convert.FromBase64String(peticion.Cuerpo);
        ReglasRegistro.Requerir(cuerpo.Length <= plan.Configuracion.MaxBytesGit, "Peticion Git excesiva.");
        ReglasRegistro.Requerir(peticion.Metodo != "GET" || cuerpo.Length == 0, "GET Git no admite cuerpo.");
        var url = RedExterna.Destino(recurso.Url);
        var config = new ConfiguracionExterna(url.GetLeftPart(UriPartial.Authority), recurso.CredencialId is null ? "NINGUNA" : "BEARER",
            null, plan.Entorno.TiempoMaximoSegundos, plan.Configuracion.MaxBytesGit, plan.Configuracion.MaxSolicitudesGit);
        var respuesta = await transporte.EnviarAsync(new(plan.Oficina, recurso.CredencialId, config,
            new Uri(recurso.Url + peticion.Ruta), peticion.Metodo, null,
            new Dictionary<string, string> { ["Accept"] = "application/x-" + servicio + "-advertisement" },
            plan.Configuracion.MaxBytesGit, VersionCredencial: recurso.VersionCredencial),
            peticion.Metodo == "GET" ? null : cuerpo, "application/x-" + servicio + "-request", recurso.UsuarioToken, ct);
        return new(respuesta.Estado, respuesta.TipoContenido, Convert.ToBase64String(respuesta.Contenido));
    }
}
