using System.Text.Json;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Providers;

public sealed record PaginaModelos(IReadOnlyList<ModeloDescubierto> Modelos, string? Siguiente);

public static class CatalogoPaginado
{
    public static async Task<IReadOnlyList<ModeloDescubierto>> DescargarAsync(
        TransporteProveedor transporte,
        ConexionProveedor conexion,
        string parametroCursor,
        Action<HttpRequestMessage> autenticar,
        Func<JsonElement, PaginaModelos> interpretar,
        CancellationToken cancellationToken)
    {
        var modelos = new List<ModeloDescubierto>();
        var cursores = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;
        for (var numero = 0; numero < transporte.MaxPaginas; numero++)
        {
            var ruta = transporte.Configuracion(conexion.Codigo).RutaModelos;
            if (cursor is not null)
            {
                var separador = ruta.Contains('?') ? "&" : "?";
                ruta += separador + parametroCursor + "=" + Uri.EscapeDataString(cursor);
            }
            using var documento = await transporte.EnviarAsync(conexion, ruta, HttpMethod.Get, null, autenticar, cancellationToken);
            var pagina = interpretar(documento.RootElement);
            modelos.AddRange(pagina.Modelos);
            cursor = pagina.Siguiente;
            if (string.IsNullOrEmpty(cursor))
            {
                return modelos;
            }
            if (!cursores.Add(cursor))
            {
                throw new FalloProveedor("PAGINACION_INVALIDA");
            }
        }
        throw new FalloProveedor("CATALOGO_EXCEDE_LIMITE_PAGINAS");
    }
}
