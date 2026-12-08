using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Domain;

public sealed class InvocacionHerramientaRecurso
{
    public Guid InvocacionId { get; private set; }
    public string RolRecurso { get; private set; } = string.Empty;
    public Guid RecursoId { get; private set; }
    public Guid OficinaId { get; private set; }
    public long VersionRecurso { get; private set; }
    public string ModoAcceso { get; private set; } = string.Empty;
    public string AutorizacionAplicada { get; private set; } = "{}";

    public static void ValidarModo(string modo)
    {
        ReglasRegistro.Requerir(modo is "LECTURA" or "ESCRITURA" or "LECTURA_ESCRITURA", "Modo de acceso invalido.");
    }

    public static InvocacionHerramientaRecurso Crear(Guid oficina, Guid invocacion, Guid recurso,
        string rol, long version, string modo, string evidencia)
    {
        ValidarModo(modo);
        return new InvocacionHerramientaRecurso
        {
            OficinaId = oficina, InvocacionId = invocacion, RecursoId = recurso,
            RolRecurso = rol, VersionRecurso = version, ModoAcceso = modo, AutorizacionAplicada = evidencia
        };
    }

}
