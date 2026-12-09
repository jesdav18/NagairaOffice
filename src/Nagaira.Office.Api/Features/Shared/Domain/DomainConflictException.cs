namespace Nagaira.Office.Features.Shared.Domain;

public class DomainConflictException(string message) : Exception(message)
{
}
