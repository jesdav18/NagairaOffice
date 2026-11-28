using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Nagaira.Office.Features.Oficinas.Infrastructure.Controllers;

namespace Nagaira.Office.Infrastructure.Configuration;

public sealed class OfficeRouteConvention(EndpointOptions endpoints) : IControllerModelConvention
{
    public void Apply(ControllerModel controller)
    {
        var route = ObtenerRuta(controller);

        if (string.IsNullOrWhiteSpace(route))
        {
            throw new InvalidOperationException($"Falta configurar la ruta de {controller.ControllerName} en Endpoints:Features.");
        }

        foreach (var selector in controller.Selectors)
        {
            selector.AttributeRouteModel = new AttributeRouteModel
            {
                Template = route
            };
        }
    }

    private string? ObtenerRuta(ControllerModel controller)
    {
        if (controller.ControllerType == typeof(OficinaController))
        {
            return endpoints.Oficinas;
        }

        return endpoints.Features.GetValueOrDefault(controller.ControllerName);
    }
}
