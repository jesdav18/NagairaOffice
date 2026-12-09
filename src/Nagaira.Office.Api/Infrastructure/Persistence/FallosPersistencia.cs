using Npgsql;

namespace Nagaira.Office.Infrastructure.Persistence;

public static class FallosPersistencia
{
    public static bool EsTransitorio(Exception error)
        => error is ConfirmacionPendienteException
            || error is NpgsqlException { IsTransient: true }
            || error.InnerException is not null && EsTransitorio(error.InnerException);

    public static string Describir(Exception error)
    {
        var cadena = new List<string>();
        for (Exception? actual = error; actual is not null; actual = actual.InnerException)
        {
            // Never log connection strings, SQL parameters or arbitrary provider payloads.
            cadena.Add(actual is PostgresException pg ? $"{actual.GetType().Name} SQLSTATE={pg.SqlState}"
                : actual is TimeoutException ? "TimeoutException: tiempo de espera agotado"
                : actual.GetType().Name);
        }
        return string.Join(" -> ", cadena);
    }
}

public sealed class ConfirmacionPendienteException(Exception inner)
    : Exception("Confirmacion de persistencia pendiente; el resultado se conserva para recuperacion.", inner);
