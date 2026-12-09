using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Domain;

// Solo para contencion transitoria confirmada antes de iniciar una operacion.
public sealed class HerramientaOcupadaException(string message) : DomainConflictException(message);
