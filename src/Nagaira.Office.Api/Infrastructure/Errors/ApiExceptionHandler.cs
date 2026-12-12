using Microsoft.AspNetCore.Diagnostics;
using Nagaira.Office.Features.Ambiente.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Shared.Domain;
using Npgsql;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Infrastructure.Errors;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problem = CreateProblem(exception);
        LogException(exception, problem.Status!.Value);
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        await Results.Problem(problem).ExecuteAsync(httpContext);
        return true;
    }

    private static ProblemDetails CreateProblem(Exception exception)
    {
        var databaseError = BuscarErrorPostgres(exception);

        if (databaseError is not null)
        {
            return CrearProblemaPostgres(databaseError);
        }

        var (status, title, detail) = exception switch
        {
            AmbienteNoDisponibleException => (StatusCodes.Status503ServiceUnavailable, "Ambiente en recuperacion", exception.Message),
            AccesoDenegadoException => (StatusCodes.Status403Forbidden, "Acceso denegado", exception.Message),
            FalloProveedor => (StatusCodes.Status502BadGateway, "Error de proveedor", "No se pudo completar la operaci?n con el proveedor."),
            DomainValidationException => (StatusCodes.Status400BadRequest, "Solicitud inválida", exception.Message),
            ResourceNotFoundException => (StatusCodes.Status404NotFound, "Registro no encontrado", exception.Message),
            DomainConflictException => (StatusCodes.Status409Conflict, "Conflicto de estado", exception.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflicto de concurrencia", "El registro cambió. Consulte su estado y vuelva a intentar."),
            _ => (StatusCodes.Status500InternalServerError, "Error interno", "No se pudo completar la solicitud.")
        };

        return new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail
        };
    }

    private static NpgsqlException? BuscarErrorPostgres(Exception exception)
    {
        for (Exception? actual = exception; actual is not null; actual = actual.InnerException)
        {
            if (actual is NpgsqlException postgres)
            {
                return postgres;
            }
        }

        return null;
    }

    private static ProblemDetails CrearProblemaPostgres(NpgsqlException exception)
    {
        var (status, detail) = exception switch
        {
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } =>
                (StatusCodes.Status409Conflict, "La clave o asignación ya existe, incluso si está inactiva."),
            PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } =>
                (StatusCodes.Status409Conflict, "El registro tiene referencias incompatibles o dependientes."),
            PostgresException { SqlState: PostgresErrorCodes.CheckViolation or PostgresErrorCodes.InvalidTextRepresentation } =>
                (StatusCodes.Status400BadRequest, "Los datos incumplen una regla de integridad."),
            PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected } =>
                (StatusCodes.Status409Conflict, "Hubo una modificación concurrente. Consulte el estado y vuelva a intentar."),
            _ =>
                (StatusCodes.Status503ServiceUnavailable, "No se pudo completar la operación de persistencia. Verifique la conexión y las versiones SQL aplicadas.")
        };

        return new ProblemDetails
        {
            Status = status,
            Title = "Error de persistencia",
            Detail = detail
        };
    }

    private void LogException(Exception exception, int status)
    {
        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "La solicitud terminó con estado {StatusCode}.", status);
            return;
        }

        logger.LogWarning(exception, "La solicitud fue rechazada con estado {StatusCode}.", status);
    }
}
