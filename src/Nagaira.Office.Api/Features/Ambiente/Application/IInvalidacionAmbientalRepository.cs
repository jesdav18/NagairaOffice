namespace Nagaira.Office.Features.Ambiente.Application;

public interface IInvalidacionAmbientalRepository
{
    Task InvalidarAsync(Guid oficina, CancellationToken ct);
}
