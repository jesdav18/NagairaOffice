using System.ComponentModel.DataAnnotations;

namespace Nagaira.Office.Infrastructure.Configuration;

public sealed class EndpointOptions
{
    public const string SectionName = "Endpoints";

    [Required]
    public string Oficinas { get; set; } = string.Empty;

    [Required]
    public string Liveness { get; set; } = string.Empty;

    [Required]
    public string Readiness { get; set; } = string.Empty;

    public Dictionary<string, string> Features { get; set; } = [];
}
