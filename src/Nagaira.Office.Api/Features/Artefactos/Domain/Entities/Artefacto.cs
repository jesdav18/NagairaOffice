using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Artefactos.Domain.Entities;

public sealed class Artefacto : IRegistro<Guid, ArtefactoDatos>
{
    public Guid? ContratoFinalizacionId { get; private set; }
    public Guid? ArtefactoAnteriorId { get; private set; }
    public int? RevisionEntregable { get; private set; }
    public string? Evidencias { get; private set; }

    internal void ConfigurarEntrega(Guid contrato, Guid? anterior, int revision, string evidencias)
    {
        ReglasRegistro.Requerir(ContratoFinalizacionId is null && SolicitudId.HasValue,
            "El artefacto ya tiene un contrato o no pertenece a una solicitud.");
        ReglasRegistro.Identificador(contrato, nameof(ContratoFinalizacionId));
        ReglasRegistro.Requerir(revision > 0 && anterior != Id, "Revision de entregable invalida.");
        ContratoFinalizacionId = contrato;
        ArtefactoAnteriorId = anterior;
        RevisionEntregable = revision;
        Evidencias = evidencias;
    }

    public string? TipoMime { get; private set; }
    public long? TamanoBytes { get; private set; }
    public string? Metadatos { get; private set; }
    public DateTimeOffset? FechaExpiracion { get; private set; }

    public string? HashContenido { get; private set; }

    internal void ConfigurarOrquestacion(string? hashContenido)
    {
        HashContenido = hashContenido;
    }

    private Artefacto()
    {
    }

    public Guid Id { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid? SolicitudId { get; private set; }

    public Guid? TareaId { get; private set; }

    public Guid? EjecucionId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string Tipo { get; private set; } = string.Empty;

    public string Ubicacion { get; private set; } = string.Empty;

    public DateTimeOffset FechaCreacion { get; private set; }

    public bool Activo { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Artefacto Crear(ArtefactoDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Artefacto
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaCreacion = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(ArtefactoDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(HashContenido is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(HashContenido is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Activo = false;
    }

    private void Aplicar(ArtefactoDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        SolicitudId = datos.SolicitudId;
        TareaId = datos.TareaId;
        EjecucionId = datos.EjecucionId;
        Nombre = datos.Nombre.Trim();
        Tipo = datos.Tipo.Trim();
        Ubicacion = datos.Ubicacion.Trim();
    }

    private static void Validar(ArtefactoDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.SolicitudId, nameof(SolicitudId));
        ReglasRegistro.Identificador(datos.TareaId, nameof(TareaId));
        ReglasRegistro.Identificador(datos.EjecucionId, nameof(EjecucionId));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Tipo, nameof(Tipo));
        ReglasRegistro.Texto(datos.Ubicacion, nameof(Ubicacion));
    }
}
