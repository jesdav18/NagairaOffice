using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Repositories;
using Nagaira.Office.Features.Agentes.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.Agentes.Domain.Services;

public sealed class AgenteDomainService(
    IAgenteRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<Agente, Guid, AgenteDatos>(repository, timeProvider), IAgenteDomainService
{
    protected override Agente CrearEntidad(AgenteDatos datos, DateTimeOffset fecha)
    {
        return Agente.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Agente entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        if (entidad.PoliticaEnrutamientoId is not null)
        {
            await referencias.ExigirAsync<PoliticaEnrutamiento>(registro => registro.Id == entidad.PoliticaEnrutamientoId, "PoliticaEnrutamientoId", cancellationToken);
        }

        if (entidad.UsuarioId is not null)
        {
            await referencias.ExigirAsync<Usuario>(registro => registro.Id == entidad.UsuarioId, "UsuarioId", cancellationToken);
        }

    }
}
