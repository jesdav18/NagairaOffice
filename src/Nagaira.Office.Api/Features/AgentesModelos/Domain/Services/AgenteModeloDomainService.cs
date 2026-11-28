using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;
using Nagaira.Office.Features.AgentesModelos.Domain.Repositories;
using Nagaira.Office.Features.AgentesModelos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentesModelos.Domain.Services;

public sealed class AgenteModeloDomainService(
    IAgenteModeloRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<AgenteModelo, AgenteModeloClave, AgenteModeloDatos>(repository, timeProvider), IAgenteModeloDomainService
{
    protected override AgenteModelo CrearEntidad(AgenteModeloDatos datos, DateTimeOffset fecha)
    {
        return AgenteModelo.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(AgenteModelo entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteId, "AgenteId", cancellationToken);
        await referencias.ExigirAsync<Modelo>(registro => registro.Id == entidad.ModeloId, "ModeloId", cancellationToken);
        if (entidad.Predeterminado)
        {
            await referencias.ExigirUnicoAsync<AgenteModelo>(registro => registro.AgenteId == entidad.AgenteId && registro.ModeloId != entidad.ModeloId && registro.Predeterminado, "El agente ya tiene un modelo predeterminado activo.", cancellationToken);
        }
    }
}
