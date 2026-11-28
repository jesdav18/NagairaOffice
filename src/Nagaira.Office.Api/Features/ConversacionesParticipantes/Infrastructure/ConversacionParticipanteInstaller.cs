using Nagaira.Office.Features.ConversacionesParticipantes.Application.Interfaces;
using Nagaira.Office.Features.ConversacionesParticipantes.Application.Services;
using Nagaira.Office.Features.ConversacionesParticipantes.Application.Services.Interfaces;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Repositories;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Services;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Services.Interfaces;
using Nagaira.Office.Features.ConversacionesParticipantes.Infrastructure.Mappers;
using Nagaira.Office.Features.ConversacionesParticipantes.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Infrastructure;

public sealed class ConversacionParticipanteInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IConversacionParticipanteAppService, ConversacionParticipanteAppService>();
        services.AddScoped<IConversacionParticipanteDomainService, ConversacionParticipanteDomainService>();
        services.AddScoped<IConversacionParticipanteRepository, ConversacionParticipanteRepository>();
        services.AddSingleton<IConversacionParticipanteMapper, ConversacionParticipanteMapper>();
    }
}
