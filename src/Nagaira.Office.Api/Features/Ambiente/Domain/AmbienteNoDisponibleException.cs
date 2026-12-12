namespace Nagaira.Office.Features.Ambiente.Domain;

public sealed class AmbienteNoDisponibleException()
    : Exception("El anfitrion ambiental se esta recuperando. Se conserva el ultimo estado confirmado.");
