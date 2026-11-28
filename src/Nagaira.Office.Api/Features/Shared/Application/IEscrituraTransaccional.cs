namespace Nagaira.Office.Features.Shared.Application;

public interface IEscrituraTransaccional
{
    Task<TResult> EjecutarAsync<TResult>(Func<Task<TResult>> operacion, CancellationToken cancellationToken);
}
