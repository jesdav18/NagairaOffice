using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;

public sealed class ConversacionParticipante : IRegistro<ConversacionParticipanteClave, ConversacionParticipanteDatos>
{
    private ConversacionParticipante()
    {
    }

    public Guid OficinaId { get; private set; }

    public Guid ConversacionId { get; private set; }

    public Guid AgenteId { get; private set; }

    public DateTimeOffset FechaIngreso { get; private set; }

    public bool Activo { get; private set; }

    public ConversacionParticipanteClave Clave => new(ConversacionId, AgenteId);

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static ConversacionParticipante Crear(ConversacionParticipanteDatos datos, DateTimeOffset fecha)
    {
        var entidad = new ConversacionParticipante
        {
            Activo = true,
            FechaIngreso = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(ConversacionParticipanteDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Requerir(ConversacionId == datos.ConversacionId && AgenteId == datos.AgenteId, "La clave compuesta no se puede modificar.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Activo = false;
    }

    private void Aplicar(ConversacionParticipanteDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        ConversacionId = datos.ConversacionId;
        AgenteId = datos.AgenteId;
    }

    private static void Validar(ConversacionParticipanteDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.ConversacionId, nameof(ConversacionId));
        ReglasRegistro.Identificador(datos.AgenteId, nameof(AgenteId));
    }
}
