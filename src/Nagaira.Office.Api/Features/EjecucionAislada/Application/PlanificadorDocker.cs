using System.Text.Json;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.EjecucionAislada.Application;

public sealed class PlanificadorDocker(IOptions<DockerWorkerOptions> options)
{
    public PlanDocker Preparar(ContextoHerramienta contexto, string moneda)
    {
        var servidor = options.Value;
        ReglasRegistro.Requerir(Path.IsPathFullyQualified(servidor.Ejecutable)
            && Path.IsPathFullyQualified(servidor.DirectorioSnapshots) && !string.IsNullOrWhiteSpace(servidor.Contexto)
            && servidor.MaxSnapshotBytes > 0 && servidor.MaxArchivos > 0
            && servidor.MaxAlmacenamientoBytes > 0 && servidor.TiempoLimpiezaSegundos > 0,
            "El administrador debe configurar DockerWorker en el servidor.");
        using var snapshot = JsonDocument.Parse(contexto.Configuracion);
        var perfil = snapshot.RootElement.GetProperty("entorno");
        ReglasRegistro.Requerir(perfil.ValueKind == JsonValueKind.Object && contexto.Accion.RequiereEntorno,
            "Docker requiere un entorno autorizado.");
        var entorno = JsonDocker.Leer<EntornoEjecucionDatos>(perfil.GetProperty("datos").GetRawText());
        var configuracion = JsonDocker.Leer<ConfiguracionDocker>(entorno.Configuracion);
        ReglasRegistro.Requerir(entorno.TipoAdaptador == "DOCKER" && entorno.CredencialId is null
            && servidor.ImagenesAutorizadas.Contains(configuracion.Imagen, StringComparer.Ordinal)
            && configuracion.Imagen.StartsWith("sha256:", StringComparison.Ordinal), "Imagen o gestor Docker no autorizado.");
        ReglasRegistro.Requerir(JsonDocker.Leer<RedDocker>(entorno.PoliticaRed).Modo == "SIN_RED"
            && JsonDocker.Leer<ArchivosDocker>(entorno.PoliticaArchivos).Raiz == "/workspace",
            "Este worker exige SIN_RED y espacios administrados en /workspace.");
        var permisos = JsonDocker.Leer<OperacionesDocker>(entorno.PoliticaOperaciones);
        using var contrato = JsonDocument.Parse(contexto.Accion.ConfiguracionOperacion);
        ReglasRegistro.Requerir(contrato.RootElement.TryGetProperty("costoMaximo", out _)
            && contrato.RootElement.TryGetProperty("moneda", out _), "Declara costoMaximo y moneda.");
        var operacion = JsonDocker.Leer<OperacionDocker>(contexto.Accion.ConfiguracionOperacion);
        ReglasRegistro.Requerir(operacion.Operacion is "leer" or "listar" or "escribir" or "ejecutar" or "git_clonar" or "git_actualizar" or "git_publicar"
            && permisos.Acciones.Contains(operacion.Operacion) && operacion.CostoMaximo >= 0
            && operacion.Moneda == moneda, "Operacion o costo no autorizado.");
        ParametrosDocker parametros;
        try { parametros = JsonDocker.Leer<ParametrosDocker>(contexto.Parametros); }
        catch (JsonException) { throw new DomainValidationException("Parametros Docker invalidos: recursoId debe ser el UUID del espacio y repositorioId el UUID del repositorio, no su nombre ni URL."); }
        var espacios = Espacios(contexto, perfil.GetProperty("Id").GetGuid(), entorno.ModoPersistencia);
        ReglasRegistro.Requerir(espacios.Any(x => x.Id == parametros.RecursoId), "El recurso destino no fue autorizado.");
        var modifica = operacion.Operacion is "escribir" or "ejecutar" or "git_clonar" or "git_actualizar" or "git_publicar";
        ReglasRegistro.Requerir(!modifica || contexto.Accion.ClaseEfecto != "LECTURA"
            && espacios.Single(x => x.Id == parametros.RecursoId).Escritura, "Esta operacion requiere escritura.");
        ReglasRegistro.Requerir(contexto.Accion.ModoIdempotencia == "CONTROL_LOCAL", "Docker utiliza control local de idempotencia.");
        ReglasRegistro.Requerir(operacion.Operacion != "ejecutar" || parametros.Argumentos is { Length: > 0 }
            && permisos.Comandos.Contains(parametros.Argumentos[0], StringComparer.Ordinal), "Comando no autorizado.");
        var variables = JsonDocker.Leer<Dictionary<string, string>>(entorno.VariablesEntorno);
        ReglasRegistro.Requerir(variables.All(x => x.Key.Length > 0 && !x.Key.Contains('=')
            && !x.Key.Contains('\0') && !x.Value.Contains('\0')), "Variables de entorno invalidas.");
        var maxSnapshot = (int)Math.Min(servidor.MaxSnapshotBytes, entorno.LimiteDiscoBytes);
        ReglasRegistro.Requerir(contexto.Accion.MaxResultadoBytes >= 1024 && maxSnapshot >= 10240,
            "Los limites no alcanzan para la respuesta o el snapshot.");
        var repositorios = Repositorios(contexto, snapshot.RootElement, operacion, parametros, configuracion, servidor);
        return new(contexto.OficinaId, snapshot.RootElement.GetProperty("Id").GetGuid(), perfil.GetProperty("Id").GetGuid(),
            entorno, configuracion, operacion, permisos, parametros, variables, espacios,
            (int)Math.Min(contexto.Accion.MaxResultadoBytes / 8, int.MaxValue), maxSnapshot, servidor.MaxArchivos) { Repositorios = repositorios };
    }

    private static IReadOnlyList<EspacioDocker> Espacios(ContextoHerramienta contexto, Guid entorno, string persistencia)
    {
        ReglasRegistro.Requerir(contexto.Recursos.Count > 0, "Selecciona espacios autorizados.");
        var result = new List<EspacioDocker>();
        foreach (var grupo in contexto.Recursos.Where(x => x.Recurso.ModoComparticion is not null).GroupBy(x => x.Recurso.Id))
        {
            var recurso = grupo.First().Recurso;
            ReglasRegistro.Requerir(recurso.EntornoEjecucionId == entorno && recurso.ModoComparticion is "INDIVIDUAL" or "COMPARTIDO"
                && recurso.CredencialId is null, "Docker requiere espacios del entorno sin credenciales incrustadas.");
            ReglasRegistro.Requerir(grupo.All(x => x.Uso.ModoAcceso is "LECTURA" or "LECTURA_ESCRITURA"),
                "Los espacios requieren LECTURA o LECTURA_ESCRITURA explicitas.");
            result.Add(new(recurso.Id, grupo.Any(x => x.Uso.ModoAcceso == "LECTURA_ESCRITURA"), persistencia));
        }
        return result;
    }
    private static IReadOnlyList<RepositorioGit> Repositorios(ContextoHerramienta contexto, JsonElement snapshot,
        OperacionDocker operacion, ParametrosDocker parametros, ConfiguracionDocker configuracion, DockerWorkerOptions servidor)
    {
        var remotos = contexto.Recursos.Where(x => x.Recurso.ModoComparticion is null).ToArray();
        if (!operacion.Operacion.StartsWith("git_", StringComparison.Ordinal))
        {
            ReglasRegistro.Requerir(remotos.Length == 0, "Esta operacion no utiliza recursos remotos.");
            return [];
        }
        ReglasRegistro.Requerir(remotos.Length == 1 && remotos[0].Recurso.Id == parametros.RepositorioId
            && configuracion.MaxSolicitudesGit > 0 && configuracion.MaxBytesGit > 0
            && configuracion.MaxBytesGit <= servidor.MaxSnapshotBytes, "Configura un repositorio y los limites de transporte Git.");
        var uso = remotos[0];
        var recurso = uso.Recurso;
        var datos = JsonDocker.Leer<ConfiguracionRepositorio>(recurso.Configuracion);
        var uri = RedExterna.Destino(recurso.Localizador);
        ReglasRegistro.Requerir(datos.Protocolo == "GIT_HTTPS" && uri.AbsolutePath.EndsWith(".git", StringComparison.Ordinal)
            && !uri.AbsolutePath.Contains('%') && !uri.AbsolutePath.Contains("//"), "Repositorio Git HTTPS invalido.");
        var escritura = uso.Uso.ModoAcceso == "LECTURA_ESCRITURA";
        ReglasRegistro.Requerir(uso.Uso.ModoAcceso is "LECTURA" or "LECTURA_ESCRITURA"
            && (operacion.Operacion != "git_publicar" || escritura), "Publicar requiere escritura sobre el repositorio remoto.");
        long? version = recurso.CredencialId is null ? null : snapshot.GetProperty("credenciales").EnumerateArray()
            .Single(x => x.GetProperty("Id").GetGuid() == recurso.CredencialId).GetProperty("Version").GetInt64();
        return [new(recurso.Id, recurso.Localizador, recurso.CredencialId, version, datos.UsuarioToken, escritura)];
    }

}
