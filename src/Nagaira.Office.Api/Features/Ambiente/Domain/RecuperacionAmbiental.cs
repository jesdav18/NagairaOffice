namespace Nagaira.Office.Features.Ambiente.Domain;

public sealed record ContextoRecuperacionAmbiental(Guid OficinaId, Guid RevisionId,
    long VersionConfiguracion, Guid? SesionId, Guid? Generacion, bool SesionCerrada);

public static class RecuperacionAmbiental
{
    public static string? ValidarAdmision(ComandoAmbiental comando, ContextoRecuperacionAmbiental contexto)
    {
        if (comando.SesionEsperadaId != contexto.SesionId)
        {
            return "SESION_CAMBIADA";
        }
        var causa = ValidarPendiente(comando, contexto);
        if (causa is not null)
        {
            return causa;
        }
        return comando.GeneracionEsperada != contexto.Generacion ? "GENERACION_CAMBIADA" : null;
    }

    public static string? ValidarPendiente(ComandoAmbiental comando, ContextoRecuperacionAmbiental contexto)
    {
        if (comando.Estado != EstadoComandoAmbiental.PENDIENTE)
        {
            return "COMANDO_YA_RESUELTO";
        }
        if (comando.OficinaId != contexto.OficinaId)
        {
            return "OFICINA_DISTINTA";
        }
        if (comando.RevisionEsperadaId != contexto.RevisionId)
        {
            return "REVISION_CAMBIADA";
        }
        if (comando.VersionConfiguracionEsperada != contexto.VersionConfiguracion)
        {
            return "CONFIGURACION_CAMBIADA";
        }
        if (comando.SesionEsperadaId != contexto.SesionId
            && !(comando.Operacion == OperacionAmbiental.INICIAR && contexto.SesionId is null))
        {
            return "SESION_CAMBIADA";
        }
        if (contexto.SesionCerrada && comando.Operacion != OperacionAmbiental.INICIAR)
        {
            return "SESION_CERRADA";
        }
        return null;
    }
}
