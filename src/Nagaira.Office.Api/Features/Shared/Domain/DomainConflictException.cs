namespace Nagaira.Office.Features.Shared.Domain;

public sealed class DomainConflictException(string message) : Exception(message)
{
}
