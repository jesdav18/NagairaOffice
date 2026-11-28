using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Agentes.Domain.Entities;

public sealed class Agente : IRegistro<Guid, AgenteDatos>
{
    private Agente()
    {
    }

    public Guid Id { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid? PoliticaEnrutamientoId { get; private set; }

    public Guid? UsuarioId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public string Tipo { get; private set; } = string.Empty;

    public string Instrucciones { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaCreacion { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Agente Crear(AgenteDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Agente
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaCreacion = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(AgenteDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        ReglasRegistro.Requerir(OficinaId == datos.OficinaId, "OficinaId no se puede cambiar después de crear el registro.");
        Aplicar(datos);
        FechaModificacion = fecha.ToUniversalTime();
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        Activo = false;
        FechaModificacion = fecha.ToUniversalTime();
    }

    private void Aplicar(AgenteDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        PoliticaEnrutamientoId = datos.PoliticaEnrutamientoId;
        UsuarioId = datos.UsuarioId;
        Nombre = datos.Nombre.Trim();
        Descripcion = datos.Descripcion?.Trim();
        Tipo = datos.Tipo.Trim();
        Instrucciones = datos.Instrucciones.Trim();
    }

    private static void Validar(AgenteDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.PoliticaEnrutamientoId, nameof(PoliticaEnrutamientoId));
        ReglasRegistro.Identificador(datos.UsuarioId, nameof(UsuarioId));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Tipo, nameof(Tipo));
        ReglasRegistro.Texto(datos.Instrucciones, nameof(Instrucciones));
    }
}
