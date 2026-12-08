using Microsoft.Extensions.Options;
using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.CapacidadesConfiguracion.Domain;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.OficinaUi.Application;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.CapacidadesConfiguracion.Application;

public sealed class CapacidadesConfiguracionAppService(
    ICapacidadesConfiguracionRepository repository,
    IIntegridadRepository consultas,
    ReglasCapacidades reglas,
    IAccesoCatalogo acceso,
    IEscrituraTransaccional escritura,
    ISecretosEditables secretos,
    TimeProvider reloj,
    IOptions<DockerWorkerOptions>? docker = null)
{
    public async Task<object> ListarAsync(Guid oficina, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        var credenciales = await consultas.ListarAsync<ProveedorCredencial>(x => x.OficinaId == oficina, ct, true);
        return new
        {
            PerfilesEntorno = PerfilesEntorno(),
            Herramientas = await consultas.ListarAsync<Herramienta>(x => x.OficinaId == oficina || x.OficinaId == null, ct, true),
            Agentes = await consultas.ListarAsync<Agente>(x => x.OficinaId == oficina, ct),
            Permisos = await consultas.ListarAsync<Permiso>(x => x.Activo, ct),
            Proveedores = await consultas.ListarAsync<Proveedor>(x => x.Activo, ct),
            Asignaciones = await consultas.ListarAsync<AgenteHerramienta>(x => x.OficinaId == oficina, ct, true),
            Reglas = await consultas.ListarAsync<AgentePermiso>(x => x.OficinaId == oficina, ct),
            Credenciales = credenciales.Select(x => new
            {
                x.Id, x.Nombre, x.ProveedorId, x.TipoCredencial, x.DestinoAutorizado,
                x.Version, x.Activo, x.FechaExpiracion
            })
        };
    }

    private PerfilEntornoDocker[] PerfilesEntorno()
    {
        if (docker is null)
        {
            return [];
        }
        var opciones = docker.Value;
        return opciones.Perfiles.Where(perfil => perfil.Datos.TipoAdaptador == "DOCKER"
            && opciones.ImagenesAutorizadas.Contains(JsonDocker.Leer<ConfiguracionDocker>(perfil.Datos.Configuracion).Imagen))
            .ToArray();
    }

    public async Task<Herramienta> HerramientaAsync(Guid oficina, Guid id, GuardarHerramientaConfiguracion datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        return await escritura.EjecutarAsync(async () =>
        {
            var entidad = await repository.HerramientaAsync(oficina, id, ct);
            var entrada = new HerramientaDatos(oficina, datos.Nombre, datos.Descripcion, datos.Codigo, datos.Tipo, datos.Configuracion);
            if (entidad is null)
            {
                ReglasRegistro.Requerir(datos.Version == 0, "Herramienta no disponible.");
                entidad = Herramienta.Crear(entrada, reloj.GetUtcNow());
                entidad.Identificar(id);
                await repository.AgregarAsync(entidad, ct);
            }
            else
            {
                ReglasRegistro.Requerir(entidad.Version == datos.Version, "La herramienta cambio.");
                entidad.ConfigurarDisponibilidad(true);
                entidad.Actualizar(entrada, reloj.GetUtcNow());
            }
            entidad.ConfigurarConexion(datos.ConexionId, entidad.Version);
            entidad.ConfigurarDisponibilidad(datos.Activo);
            await reglas.HerramientaAsync(entidad, ct);
            await repository.GuardarAsync(ct);
            return entidad;
        }, ct);
    }

    public async Task<object> CredencialAsync(Guid oficina, Guid id, GuardarCredencialConfiguracion datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        try
        {
            return await escritura.EjecutarAsync(async () =>
            {
                var entidad = await repository.CredencialAsync(oficina, id, ct);
                ReglasRegistro.Requerir(entidad is null ? datos.Version == 0 : entidad.Version == datos.Version, "La credencial cambio.");
                var referencia = await ReferenciaAsync(oficina, datos, entidad, ct);
                var entrada = new ProveedorCredencialDatos(datos.ProveedorId, oficina, datos.Nombre, referencia);
                if (entidad is null)
                {
                    entidad = ProveedorCredencial.Crear(entrada, reloj.GetUtcNow());
                    entidad.Identificar(id);
                    await repository.AgregarAsync(entidad, ct);
                }
                else
                {
                    entidad.ConfigurarDisponibilidad(true);
                    entidad.Actualizar(entrada, reloj.GetUtcNow());
                }
                entidad.Configurar(datos.TipoCredencial, datos.DestinoAutorizado, null, datos.FechaExpiracion, entidad.Version);
                entidad.ConfigurarDisponibilidad(datos.Activo);
                await reglas.CredencialAsync(entidad, ct);
                await repository.GuardarAsync(ct);
                return new { entidad.Id, entidad.Nombre, entidad.Version, entidad.Activo };
            }, ct);
        }
        finally
        {
            datos.Secreto = null;
        }
    }

    private async Task<string> ReferenciaAsync(Guid oficina, GuardarCredencialConfiguracion datos, ProveedorCredencial? entidad, CancellationToken ct)
    {
        ReglasRegistro.Requerir(string.IsNullOrEmpty(datos.Secreto) || string.IsNullOrEmpty(datos.ReferenciaEntorno), "Selecciona secreto o referencia, no ambos.");
        if (!string.IsNullOrEmpty(datos.Secreto))
        {
            return await secretos.GuardarAsync(oficina, new Secreto(datos.Secreto), ct);
        }
        if (!string.IsNullOrEmpty(datos.ReferenciaEntorno))
        {
            ReglasRegistro.Requerir(datos.ReferenciaEntorno.StartsWith("env:", StringComparison.Ordinal), "Solo se admite una referencia de entorno externa.");
            return datos.ReferenciaEntorno;
        }
        return entidad?.SecretoReferencia ?? throw new DomainValidationException("Indica un secreto o referencia de entorno.");
    }

    public async Task<AgentePermiso> PermisoAsync(Guid oficina, Guid id, GuardarPermisoConfiguracion datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        return await escritura.EjecutarAsync(async () =>
        {
            var entidad = await repository.PermisoAsync(oficina, id, ct);
            var entrada = new AgentePermisoDatos(datos.AgenteId, datos.PermisoId, datos.NivelAutorizacion);
            if (entidad is null)
            {
                ReglasRegistro.Requerir(datos.Version == 0, "Permiso no disponible.");
                entidad = AgentePermiso.Crear(entrada, reloj.GetUtcNow());
                entidad.Identificar(id);
                await repository.AgregarAsync(entidad, ct);
            }
            else
            {
                ReglasRegistro.Requerir(entidad.Version == datos.Version, "El permiso cambio.");
                entidad.Actualizar(entrada, reloj.GetUtcNow());
            }
            entidad.ConfigurarAlcance(oficina, datos.HerramientaId, datos.AccionHerramientaId, datos.RecursoId,
                datos.EntornoId, datos.Restricciones, datos.VigenteDesde, datos.VigenteHasta, datos.Activo, entidad.Version);
            await reglas.PermisoAsync(entidad, ct);
            await repository.GuardarAsync(ct);
            return entidad;
        }, ct);
    }

    public async Task AsignarAsync(Guid oficina, GuardarAsignacion datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        await escritura.EjecutarAsync(async () =>
        {
            await reglas.AsignacionAsync(oficina, datos.AgenteId, datos.HerramientaId, ct);
            await repository.AsignarAsync(oficina, datos, reloj.GetUtcNow(), ct);
            await repository.GuardarAsync(ct);
            return true;
        }, ct);
    }
}
