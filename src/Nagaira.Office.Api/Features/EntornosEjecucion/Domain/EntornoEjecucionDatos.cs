namespace Nagaira.Office.Features.EntornosEjecucion.Domain;

public sealed record EntornoEjecucionDatos(
    string Codigo,
    string Nombre,
    string TipoAdaptador,
    string Configuracion,
    Guid? CredencialId,
    int LimiteCpuMillicores,
    long LimiteMemoriaBytes,
    long LimiteDiscoBytes,
    int LimiteProcesos,
    int TiempoMaximoSegundos,
    string PoliticaRed,
    string PoliticaArchivos,
    string PoliticaOperaciones,
    string VariablesEntorno,
    string ModoPersistencia,
    int RetencionSegundos);
