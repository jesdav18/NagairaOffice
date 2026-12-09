using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public sealed class ContratoFinalizacion
{
    private ContratoFinalizacion()
    {
    }

    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public Guid SolicitudId { get; private set; }
    public Guid? TareaId { get; private set; }
    public Guid PoliticaOrquestacionId { get; private set; }
    public Guid? ContratoAnteriorId { get; private set; }
    public int Revision { get; private set; }
    public string Objetivo { get; private set; } = string.Empty;
    public string Criterios { get; private set; } = string.Empty;
    public string Fuentes { get; private set; } = string.Empty;
    public string Huella { get; private set; } = string.Empty;
    public string ModoRevision { get; private set; } = string.Empty;
    public bool ExigirRevisorDistinto { get; private set; }
    public DateTimeOffset FechaCreacion { get; private set; }

    public static ContratoFinalizacion Crear(Guid oficina, Guid solicitud, Guid? tarea,
        Guid politica, ContratoFinalizacion? anterior, string objetivo, string criterios,
        string fuentes, string huella, string modo, bool independiente, DateTimeOffset ahora)
    {
        ReglasRegistro.Identificador(oficina, nameof(OficinaId));
        ReglasRegistro.Identificador(solicitud, nameof(SolicitudId));
        ReglasRegistro.Identificador(politica, nameof(PoliticaOrquestacionId));
        ReglasRegistro.Texto(objetivo, nameof(Objetivo));
        ReglasRegistro.Texto(criterios, nameof(Criterios));
        ReglasRegistro.Requerir(modo is "USUARIO" or "AGENTE", "Modo de revision no reconocido.");
        ReglasRegistro.Requerir(anterior is null || anterior.OficinaId == oficina
            && anterior.SolicitudId == solicitud && anterior.TareaId == tarea,
            "La revision anterior pertenece a otro trabajo.");
        return new ContratoFinalizacion
        {
            Id = Guid.NewGuid(),
            OficinaId = oficina,
            SolicitudId = solicitud,
            TareaId = tarea,
            PoliticaOrquestacionId = politica,
            ContratoAnteriorId = anterior?.Id,
            Revision = checked((anterior?.Revision ?? 0) + 1),
            Objetivo = objetivo,
            Criterios = criterios,
            Fuentes = fuentes,
            Huella = huella,
            ModoRevision = modo,
            ExigirRevisorDistinto = independiente,
            FechaCreacion = ahora.ToUniversalTime()
        };
    }
}
