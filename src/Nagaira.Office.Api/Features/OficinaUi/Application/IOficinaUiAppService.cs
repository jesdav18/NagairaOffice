using System.ComponentModel.DataAnnotations;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.OficinaUi.Application;

public sealed class RegistrarConexionDto
{
    public Guid OficinaId { get; set; }
    [Required]
    public string Codigo { get; set; } = string.Empty;
    [Required]
    public string Nombre { get; set; } = string.Empty;
    [Required]
    public string ApiKey { get; set; } = string.Empty;
}

public interface ISecretosEditables
{
    Task<string> GuardarAsync(Guid oficinaId, Secreto secreto, CancellationToken cancellationToken);
}

public sealed record ConfiguracionUiDto(string Oficinas, IReadOnlyDictionary<string, string> Rutas, IReadOnlyList<string> Proveedores);

public interface IConfiguracionUi
{
    ConfiguracionUiDto Obtener();
}

public interface IOficinaUiAppService
{
    ConfiguracionUiDto ObtenerConfiguracion();

    Task<ProveedorCredencialDto> RegistrarAsync(RegistrarConexionDto solicitud, CancellationToken cancellationToken);
}
