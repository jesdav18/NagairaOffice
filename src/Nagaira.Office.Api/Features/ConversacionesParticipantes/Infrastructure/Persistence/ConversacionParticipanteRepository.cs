using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Infrastructure.Persistence;

public sealed class ConversacionParticipanteRepository(OfficeDbContext context)
    : RegistroRepository<ConversacionParticipante, ConversacionParticipanteClave, ConversacionParticipanteDatos>(context), IConversacionParticipanteRepository
{
    protected override Expression<Func<ConversacionParticipante, bool>> FiltrarClave(ConversacionParticipanteClave clave)
    {
        return entidad => entidad.ConversacionId == clave.ConversacionId && entidad.AgenteId == clave.AgenteId;
    }
}
