using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Repositories;
using Nagaira.Office.Features.Oficinas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Oficinas.Domain.Services;

public sealed class OficinaDomainService(
    IOficinaRepository repository,
    TimeProvider timeProvider) : IOficinaDomainService
{
    public Oficina Crear(string nombre, string? descripcion)
    {
        return Oficina.Crear(nombre, descripcion, timeProvider.GetUtcNow());
    }

    public async Task<Oficina> ObtenerActivaAsync(Guid id, CancellationToken cancellationToken)
    {
        var oficina = await repository.ObtenerActivaAsync(id, cancellationToken);

        return oficina ?? throw new ResourceNotFoundException("La oficina no existe o está desactivada.");
    }

    public void Actualizar(Oficina oficina, string nombre, string? descripcion)
    {
        oficina.Actualizar(nombre, descripcion, timeProvider.GetUtcNow());
    }

    public void Desactivar(Oficina oficina)
    {
        oficina.Desactivar(timeProvider.GetUtcNow());
    }

    public async Task AsignarReferenciasAsync(
        Oficina oficina,
        Guid? politicaId,
        Guid? orquestadorId,
        CancellationToken cancellationToken)
    {
        if (politicaId.HasValue)
        {
            ReglasRegistro.Requerir(await repository.ExistePoliticaActivaAsync(politicaId.Value, cancellationToken),
                "La política no existe o está inactiva.");
        }

        if (orquestadorId.HasValue)
        {
            ReglasRegistro.Requerir(await repository.ExisteAgenteEnOficinaAsync(orquestadorId.Value, oficina.Id, cancellationToken),
                "El orquestador debe ser un agente activo de esta oficina.");
        }

        oficina.AsignarReferencias(politicaId, orquestadorId);
    }
}
