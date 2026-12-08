using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Oficinas.Domain.Entities;

public sealed class Oficina
{
    public Guid? PoliticaOrquestacionId { get; private set; }

    internal void ConfigurarOrquestacion(Guid? politicaOrquestacionId)
    {
        PoliticaOrquestacionId = politicaOrquestacionId;
    }

    private Oficina()
    {
    }

    public Guid Id { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public bool Activo { get; private set; }

    public Guid? PoliticaEnrutamientoId { get; private set; }

    public Guid? AgenteOrquestadorId { get; private set; }

    public DateTimeOffset FechaCreacion { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public static Oficina Crear(string nombre, string? descripcion, DateTimeOffset fecha)
    {
        return new Oficina
        {
            Id = Guid.NewGuid(),
            Nombre = NormalizarNombre(nombre),
            Descripcion = descripcion?.Trim(),
            Activo = true,
            FechaCreacion = fecha.ToUniversalTime()
        };
    }

    public void Actualizar(string nombre, string? descripcion, DateTimeOffset fecha)
    {
        ValidarActiva();
        var nombreNormalizado = NormalizarNombre(nombre);
        var fechaNormalizada = ValidarFechaModificacion(fecha);
        Nombre = nombreNormalizado;
        Descripcion = descripcion?.Trim();
        FechaModificacion = fechaNormalizada;
    }

    public void Desactivar(DateTimeOffset fecha)
    {
        ValidarActiva();
        FechaModificacion = ValidarFechaModificacion(fecha);
        Activo = false;
    }

    public void AsignarReferencias(Guid? politicaId, Guid? orquestadorId)
    {
        ValidarActiva();
        ReglasRegistro.Identificador(politicaId, nameof(PoliticaEnrutamientoId));
        ReglasRegistro.Identificador(orquestadorId, nameof(AgenteOrquestadorId));
        PoliticaEnrutamientoId = politicaId;
        AgenteOrquestadorId = orquestadorId;
    }

    private static string NormalizarNombre(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new DomainValidationException("El nombre de la oficina es obligatorio.");
        }

        return nombre.Trim();
    }

    private void ValidarActiva()
    {
        if (!Activo)
        {
            throw new DomainConflictException("La oficina está desactivada.");
        }
    }

    private DateTimeOffset ValidarFechaModificacion(DateTimeOffset fecha)
    {
        var fechaUtc = fecha.ToUniversalTime();

        if (fechaUtc < (FechaModificacion ?? FechaCreacion))
        {
            throw new DomainValidationException("La fecha de modificación no puede retroceder.");
        }

        return fechaUtc;
    }
}
