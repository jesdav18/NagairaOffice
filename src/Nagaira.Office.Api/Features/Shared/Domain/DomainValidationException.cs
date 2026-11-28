namespace Nagaira.Office.Features.Shared.Domain;

public sealed class DomainValidationException(string message) : Exception(message)
{
}
