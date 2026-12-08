using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Domain;

public static class RedExterna
{
    public static Uri Destino(string texto)
    {
        ReglasRegistro.Requerir(Uri.TryCreate(texto, UriKind.Absolute, out var uri)
            && uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo)
            && string.IsNullOrEmpty(uri.Fragment) && string.IsNullOrEmpty(uri.Query),
            "Se requiere un destino HTTPS sin credenciales, query ni fragmentos.");
        return uri!;
    }

    public static void Cabecera(string? nombre)
    {
        ReglasRegistro.Requerir(nombre is not null && Regex.IsMatch(nombre, "^[A-Za-z][A-Za-z0-9-]*$")
            && !new[] { "host", "cookie", "authorization", "content-length", "transfer-encoding", "connection", "proxy-authorization", "accept", "content-type", "mcp-session-id", "mcp-protocol-version", "upgrade", "te", "trailer", "expect" }
                .Contains(nombre.ToLowerInvariant()), "Cabecera personalizada no permitida.");
    }

    public static bool Publica(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return false;
        var b = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return (b[0] & 0xe0) == 0x20 && !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8)
                && !(b[0] == 0x20 && b[1] == 0x02) && !(b[0] == 0x20 && b[1] == 0x01 && b[2] < 2);
        return address.ToString() != "168.63.129.16" && b[0] != 0 && b[0] != 10 && b[0] != 127 && b[0] < 224
            && !(b[0] == 169 && b[1] == 254) && !(b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            && !(b[0] == 192 && (b[1] == 168 || b[1] == 0 || b[1] == 2 || b[1] == 88))
            && !(b[0] == 100 && b[1] >= 64 && b[1] <= 127)
            && !(b[0] == 198 && (b[1] == 18 || b[1] == 19 || b[1] == 51))
            && !(b[0] == 203 && b[1] == 0 && b[2] == 113);
    }

    public static Uri Ruta(Uri baseUri, string ruta)
    {
        ReglasRegistro.Requerir(!ruta.Contains('\\') && !ruta.Contains('?') && !ruta.Contains('#')
            && !ruta.StartsWith("//") && !ruta.Contains(":") && !ruta.Contains('%')
            && !ruta.Split('/').Any(x => x is "." or ".."), "Ruta externa no permitida.");
        var uri = new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/" + ruta.TrimStart('/'));
        ReglasRegistro.Requerir(uri.GetLeftPart(UriPartial.Authority) == baseUri.GetLeftPart(UriPartial.Authority),
            "La operacion cambio el destino autorizado.");
        return uri;
    }
}
