namespace Nagaira.Office.Features.Shared.Domain;

public sealed class ResourceNotFoundException(string message) : Exception(message)
{
}
