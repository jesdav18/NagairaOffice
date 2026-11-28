using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.OficinaUi.Domain;

public static class ReglasConexionOficina
{
    public static void Validar(string nombre, string clave, bool oficinaDisponible)
    {
        ReglasRegistro.Texto(nombre, "Nombre");
        ReglasRegistro.Texto(clave, "API Key");
        ReglasRegistro.Requerir(!clave.Any(char.IsWhiteSpace), "La clave no puede contener espacios.");
        ReglasRegistro.Requerir(oficinaDisponible, "La oficina no esta disponible.");
    }
}
