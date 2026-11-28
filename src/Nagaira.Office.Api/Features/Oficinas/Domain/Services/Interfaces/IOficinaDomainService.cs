using Nagaira.Office.Features.Oficinas.Domain.Entities;

namespace Nagaira.Office.Features.Oficinas.Domain.Services.Interfaces;

public interface IOficinaDomainService
{
    Oficina Crear(string nombre, string? descripcion);

    Task<Oficina> ObtenerActivaAsync(Guid id, CancellationToken cancellationToken);

    void Actualizar(Oficina oficina, string nombre, string? descripcion);

    void Desactivar(Oficina oficina);

    Task AsignarReferenciasAsync(
        Oficina oficina,
        Guid? politicaId,
        Guid? orquestadorId,
        CancellationToken cancellationToken);
}
