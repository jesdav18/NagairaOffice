namespace Nagaira.Office.Features.Ambiente.Application;

public interface IConfirmadorCheckpointAmbiental
{
    void ConfigurarConcurrencia(int limite);
    Task ConfirmarAsync(EscrituraCheckpointAmbiental escritura, bool conciliar, CancellationToken ct);
}
