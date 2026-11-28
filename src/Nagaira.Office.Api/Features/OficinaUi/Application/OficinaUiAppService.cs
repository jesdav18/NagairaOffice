using Microsoft.Extensions.Options;
using Nagaira.Office.Features.OficinaUi.Domain;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Application.Dtos;
using Nagaira.Office.Features.Proveedores.Application.Services.Interfaces;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Services.Interfaces;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.OficinaUi.Application;

public sealed class OficinaUiAppService(
    IConfiguracionUi configuracionUi,
    IProveedorAppService proveedores,
    IProveedorCredencialAppService credenciales,
    IIntegridadRepository integridad,
    ISecretosEditables secretos,
    IOptions<RouterOptions> options) : IOficinaUiAppService
{
    public ConfiguracionUiDto ObtenerConfiguracion()
    {
        return configuracionUi.Obtener();
    }

    public async Task<ProveedorCredencialDto> RegistrarAsync(RegistrarConexionDto solicitud, CancellationToken cancellationToken)
    {
        var oficinaDisponible = await integridad.ExisteAsync<Oficina>(item => item.Id == solicitud.OficinaId, cancellationToken);
        ReglasConexionOficina.Validar(solicitud.Nombre, solicitud.ApiKey, oficinaDisponible);
        var codigo = solicitud.Codigo.ToUpperInvariant();
        var configuracion = options.Value.Proveedores.GetValueOrDefault(codigo)
            ?? throw new DomainValidationException("Proveedor no configurado.");
        var existentes = await proveedores.ListarAsync(cancellationToken);
        var proveedor = existentes.FirstOrDefault(item => item.Codigo == codigo && item.UrlBase.TrimEnd('/') == configuracion.UrlBase.TrimEnd('/'))
            ?? await proveedores.CrearAsync(new GuardarProveedorDto(codigo, codigo, configuracion.UrlBase), cancellationToken);
        var referencia = await secretos.GuardarAsync(solicitud.OficinaId, new Secreto(solicitud.ApiKey), cancellationToken);
        solicitud.ApiKey = string.Empty;
        return await credenciales.CrearAsync(new GuardarProveedorCredencialDto(proveedor.Id, solicitud.OficinaId,
            solicitud.Nombre, referencia), cancellationToken);
    }
}
