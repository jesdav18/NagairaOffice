namespace Nagaira.Office.Features.Orquestacion.Domain;

public static class ReferenciaRevision
{
    public static Guid? Leer(string? clave)
    {
        if (clave?.StartsWith("revisar:", StringComparison.Ordinal) != true)
        {
            return null;
        }

        var partes = clave.Split(':');
        return partes.Length >= 2 && Guid.TryParse(partes[1], out var id) ? id : null;
    }
}
