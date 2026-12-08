using System.Linq.Expressions;

namespace Nagaira.Office.Features.Shared.Domain;

public sealed class IntegridadReferencias(IIntegridadRepository repository)
{
    public async Task ExigirAsync<TEntity>(
        Expression<Func<TEntity, bool>> filtro,
        string campo,
        CancellationToken cancellationToken, bool incluirInactivos = false) where TEntity : class
    {
        if (!await repository.ExisteAsync(filtro, cancellationToken, incluirInactivos))
        {
            throw new DomainValidationException($"{campo} no existe, está inactivo o pertenece a otro ámbito.");
        }
    }

    public async Task ExigirUnicoAsync<TEntity>(
        Expression<Func<TEntity, bool>> filtro,
        string mensaje,
        CancellationToken cancellationToken) where TEntity : class
    {
        if (await repository.ExisteAsync(filtro, cancellationToken))
        {
            throw new DomainConflictException(mensaje);
        }
    }
}
