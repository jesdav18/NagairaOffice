using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Router.Domain;

public sealed class SeleccionModelo
{
    public PoliticaRouter ResolverPolitica(ContextoRouter contexto)
    {
        var politica = contexto.PoliticaAgente ?? contexto.PoliticaOficina;
        ReglasRegistro.Requerir(politica is not null, "No existe una pol\u00edtica de enrutamiento activa.");
        ReglasRegistro.Requerir(politica!.IntentosMaximos > 0, "IntentosMaximos debe ser positivo.");
        return politica;
    }

    public IReadOnlyList<CandidatoModelo> Ordenar(SolicitudRouter solicitud, ContextoRouter contexto, PoliticaRouter politica, string moneda)
    {
        Validar(solicitud, contexto);
        var elegibles = contexto.Modelos.Where(modelo => Compatible(modelo, solicitud));
        var configurados = elegibles.Where(modelo => AdmiteDatos(politica.Estrategia, modelo.Calidad,
            modelo.PrecioEntrada, modelo.PrecioSalida, modelo.UnidadPrecioTokens, modelo.Moneda, moneda));
        var ordenados = politica.Estrategia switch
        {
            "CALIDAD" => configurados.OrderByDescending(modelo => modelo.Calidad),
            "ECONOMIA" => configurados.OrderBy(Precio),
            "EQUILIBRADO" => configurados.OrderByDescending(modelo => Precio(modelo) == 0)
                .ThenByDescending(Balance),
            "PRIORIDAD" => configurados.OrderBy(modelo => modelo.Prioridad),
            _ => throw new DomainValidationException("Estrategia de enrutamiento no reconocida.")
        };
        var resultado = ordenados.ThenBy(modelo => modelo.Prioridad)
            .ThenByDescending(modelo => modelo.Predeterminado)
            .ThenBy(modelo => modelo.Id)
            .ToArray();
        if (resultado.Length == 0)
        {
            var authorized = contexto.Modelos.Where(m => m.Activo && m.Autorizado && solicitud.Credenciales.Contains(m.Credencial.Id)).ToArray();
            var message = authorized.Length == 0 ? "Este agente no tiene un modelo activo autorizado con las credenciales disponibles. Revisa Agentes y Proveedores."
                : authorized.All(m => !m.Capacidades.Contains("TEXTO")) ? "Falta confirmar la capacidad de texto del modelo. Abre Modelos, selecciona el modelo del agente, confirma que admite texto y guarda."
                : !elegibles.Any() ? "Los modelos autorizados no admiten las capacidades, el contexto o el limite de salida solicitado. Revisa Modelos."
                : "La politica requiere datos de precio o calidad que faltan. Completa Modelos o elige Prioridad en Agentes.";
            throw new DomainValidationException(message);
        }
        return resultado;
    }

    public static bool AdmiteDatos(string estrategia, decimal? calidad, decimal? entrada,
        decimal? salida, long? unidad, string? moneda, string monedaComparacion)
    {
        var tienePrecio = entrada is >= 0 && salida is >= 0 && unidad is > 0
            && !string.IsNullOrWhiteSpace(moneda)
            && string.Equals(moneda, monedaComparacion, StringComparison.Ordinal);
        return estrategia switch
        {
            "CALIDAD" => calidad.HasValue,
            "ECONOMIA" => tienePrecio,
            "EQUILIBRADO" => calidad.HasValue && tienePrecio,
            "PRIORIDAD" => true,
            _ => throw new DomainValidationException("Estrategia de enrutamiento no reconocida.")
        };
    }

    public ConsumoRouter CalcularConsumo(CandidatoModelo modelo, RespuestaProveedor respuesta)
    {
        decimal? costo = null;
        string? motivoCostoDesconocido = null;
        var lectura = respuesta.TokensCacheLectura ?? 0;
        var escritura = respuesta.TokensCacheEscritura ?? 0;
        if (respuesta.TokensEntrada is >= 0 && respuesta.TokensSalida is >= 0
            && lectura >= 0 && escritura >= 0 && (decimal)lectura + escritura <= respuesta.TokensEntrada
            && (respuesta.TarifaSimple || respuesta.TokensCacheLectura.HasValue || respuesta.TokensCacheEscritura.HasValue)
            && (lectura == 0 || modelo.MultiplicadorCacheLectura is >= 0)
            && (escritura == 0 || modelo.MultiplicadorCacheEscritura is >= 0)
            && TienePrecio(modelo, modelo.Moneda))
        {
            try
            {
                costo = ((respuesta.TokensEntrada.Value - lectura - escritura)
                    + lectura * (modelo.MultiplicadorCacheLectura ?? 0)
                    + escritura * (modelo.MultiplicadorCacheEscritura ?? 0))
                    * modelo.PrecioEntrada / modelo.UnidadPrecioTokens
                    + respuesta.TokensSalida.Value * modelo.PrecioSalida / modelo.UnidadPrecioTokens;
            }
            catch (OverflowException)
            {
                motivoCostoDesconocido = "La tarifa configurada excede el rango monetario admitido.";
            }
        }
        if (modelo.MaxEntradaTarifa.HasValue && respuesta.TokensEntrada > modelo.MaxEntradaTarifa) costo = null;
        return new ConsumoRouter(respuesta.TokensEntrada, respuesta.TokensSalida, costo)
        {
            IdentificadorProveedor = respuesta.Identificador,
            Auditoria = System.Text.Json.JsonSerializer.Serialize(new
            {
                uso = respuesta.UsoOriginal is null ? (System.Text.Json.JsonElement?)null
                    : System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(respuesta.UsoOriginal),
                salida = respuesta.MetadatosRespuesta is null ? (System.Text.Json.JsonElement?)null
                    : System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(respuesta.MetadatosRespuesta),
                respuesta.TokensCacheLectura, respuesta.TokensCacheEscritura, respuesta.TarifaSimple,
                respuesta.FuncionesInvocadas,
                modelo.PrecioEntrada, modelo.PrecioSalida, modelo.UnidadPrecioTokens, modelo.Moneda,
                configuracionRuntime = modelo.ConfiguracionRuntime,
                origenConfiguracion = modelo.OrigenConfiguracionRuntime,
                huellaTarifa = Nagaira.Office.Features.InvocacionesHerramientas.Domain.JsonOperacion.Hash(
                    System.Text.Json.JsonSerializer.Serialize(new
                    {
                        modelo.PrecioEntrada, modelo.PrecioSalida, modelo.UnidadPrecioTokens, modelo.Moneda,
                        modelo.MultiplicadorCacheLectura, modelo.MultiplicadorCacheEscritura, modelo.MaxEntradaTarifa,
                        modelo.ConfiguracionRuntime
                    })),
                modelo.MultiplicadorCacheLectura, modelo.MultiplicadorCacheEscritura, modelo.MaxEntradaTarifa,
                costo, motivoCostoDesconocido = costo is null
                    ? motivoCostoDesconocido ?? "Uso incompleto o tarifa no configurada para las categorias/contexto recibidos."
                    : null
            })
        };
    }

    private static void Validar(SolicitudRouter solicitud, ContextoRouter contexto)
    {
        ReglasRegistro.Requerir(solicitud.OficinaId == contexto.OficinaId && solicitud.EjecucionId == contexto.EjecucionId,
            "La ejecuci\u00f3n no pertenece a la oficina solicitada.");
        ReglasRegistro.Texto(solicitud.Texto, nameof(solicitud.Texto));
        ReglasRegistro.Requerir(solicitud.MaxTokensSalida > 0, "MaxTokensSalida debe ser positivo.");
        ReglasRegistro.Requerir(solicitud.Capacidades is not null && solicitud.Credenciales is { Count: > 0 },
            "Debe indicar capacidades y credenciales.");
        ReglasRegistro.Requerir(solicitud.Capacidades!.All(codigo => !string.IsNullOrWhiteSpace(codigo)),
            "Las capacidades deben tener un codigo valido.");
        ReglasRegistro.Requerir(contexto.Modelos.All(modelo => modelo.Credencial.OficinaId == solicitud.OficinaId),
            "Una credencial pertenece a otra oficina.");
    }

    private static bool Compatible(CandidatoModelo modelo, SolicitudRouter solicitud)
    {
        var limite = modelo.ConfiguracionRuntime?.GeneracionAdaptativa is { } adaptativa
            ? Math.Min(solicitud.MaxTokensSalida, Math.Min(adaptativa.TokensSalidaIniciales,
                modelo.MaxTokensSalida ?? solicitud.MaxTokensSalida)) : solicitud.MaxTokensSalida;
        var efectiva = solicitud with { MaxTokensSalida = limite, ConfiguracionRuntime = modelo.ConfiguracionRuntime };
        return modelo.Activo && modelo.Autorizado
            && solicitud.Credenciales.Contains(modelo.Credencial.Id)
            && modelo.Credencial.ProveedorId == modelo.ProveedorId
            && modelo.Capacidades.Contains("TEXTO")
            && solicitud.Capacidades.All(modelo.Capacidades.Contains)
            && (!modelo.MaxTokensSalida.HasValue || modelo.MaxTokensSalida >= limite)
            && (!modelo.VentanaContexto.HasValue || PresupuestoConservador(efectiva) <= modelo.VentanaContexto.Value);
    }

    public static long PresupuestoConservador(SolicitudRouter solicitud)
    {
        return checked(new ContadorTokens().Medir(solicitud).Entrada + solicitud.MaxTokensSalida);
    }

    private static bool TienePrecio(CandidatoModelo modelo, string? moneda)
    {
        return modelo.PrecioEntrada is >= 0 && modelo.PrecioSalida is >= 0
            && modelo.UnidadPrecioTokens is > 0 && !string.IsNullOrWhiteSpace(moneda)
            && string.Equals(modelo.Moneda, moneda, StringComparison.Ordinal);
    }

    private static decimal Precio(CandidatoModelo modelo)
    {
        return (modelo.PrecioEntrada!.Value + modelo.PrecioSalida!.Value) / modelo.UnidadPrecioTokens!.Value;
    }

    private static decimal Balance(CandidatoModelo modelo)
    {
        var precio = Precio(modelo);
        return precio == 0 ? modelo.Calidad!.Value : modelo.Calidad!.Value / precio;
    }
}
