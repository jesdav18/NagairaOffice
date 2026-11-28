using Microsoft.Extensions.Options;
using Nagaira.Office.Features.OficinaUi.Application;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Infrastructure.Configuration;

namespace Nagaira.Office.Features.OficinaUi.Infrastructure;

public sealed class ConfiguracionUi(IOptions<EndpointOptions> endpoints, IOptions<RouterOptions> router) : IConfiguracionUi
{
    public ConfiguracionUiDto Obtener()
    {
        return new ConfiguracionUiDto(endpoints.Value.Oficinas, endpoints.Value.Features, router.Value.Proveedores.Keys.ToArray());
    }
}
