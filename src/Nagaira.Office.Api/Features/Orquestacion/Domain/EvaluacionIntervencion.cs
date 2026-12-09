namespace Nagaira.Office.Features.Orquestacion.Domain;

public enum DisposicionIntervencion
{
    Ejecutar,
    EsperarDependencias,
    EsperarResultados,
    EsperarAprobacion,
    EsperarTurno,
    Descartar
}

public sealed record EvaluacionIntervencion(
    DisposicionIntervencion Disposicion,
    string Codigo,
    string Motivo);
