using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.AgentRuntime.Domain;

public static class EsquemaDecisionModelo
{
    public static IReadOnlyList<FuncionModelo> Funciones()
    {
        var opciones = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver()
        };
        var esquema = opciones.GetJsonSchemaAsNode(typeof(DecisionAgente)).AsObject();
        var propiedades = esquema["properties"]!.AsObject();
        propiedades["referencia"] = new JsonObject { ["type"] = "string" };
        propiedades["parametros"] = new JsonObject { ["type"] = "object" };
        propiedades["seleccion"] = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = new JsonObject { ["type"] = "string" }
        };
        propiedades["archivoId"] = new JsonObject { ["type"] = "string", ["format"] = "uuid" };
        propiedades["desde"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0 };
        propiedades["maxTokens"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1 };
        propiedades["buscar"] = new JsonObject { ["type"] = "string" };
        esquema["type"] = "object";
        esquema["additionalProperties"] = false;
        esquema["required"] = new JsonArray("accion");
        return [new("proponer_decision",
            "Propone una unica decision del protocolo de la oficina. Para herramientas usa exclusivamente "
                + "las referencias, parametros y selecciones del catalogo recibido. El dominio valida "
                + "permisos, contratos y estados antes de aplicar cualquier efecto.",
            JsonSerializer.SerializeToElement(esquema))];
    }
}
