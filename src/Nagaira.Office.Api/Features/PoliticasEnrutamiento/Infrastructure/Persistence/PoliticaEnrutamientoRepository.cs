using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Infrastructure.Persistence;

public sealed class PoliticaEnrutamientoRepository(OfficeDbContext context)
    : RegistroRepository<PoliticaEnrutamiento, Guid, PoliticaEnrutamientoDatos>(context), IPoliticaEnrutamientoRepository
{
    protected override Expression<Func<PoliticaEnrutamiento, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
