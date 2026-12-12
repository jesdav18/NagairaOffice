using System.Collections.Concurrent;
using System.Collections.Immutable;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Ambiente.Application;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class CacheEntornosAmbientales
{
    private readonly ConcurrentDictionary<Guid, EntornoAmbientalActual> entornos = new();

    public void Retener(EntornoAmbientalActual entorno)
    {
        entornos[entorno.OficinaId] = entorno with { Agentes = [] };
    }

    public EntornoAmbientalActual? Obtener(Guid oficina, Guid apariencia, Guid revision, long versionConfiguracion)
    {
        return entornos.TryGetValue(oficina, out var entorno)
            && entorno.AparienciaId == apariencia && entorno.RevisionId == revision
            && entorno.VersionConfiguracion == versionConfiguracion ? entorno : null;
    }

    public void ActualizarPuestos(IdentidadSesionAmbiental identidad, long versionConfiguracion, ImmutableDictionary<Guid, Guid> puestos)
    {
        while (entornos.TryGetValue(identidad.OficinaId, out var actual))
        {
            if (actual.AparienciaId != identidad.AparienciaId || actual.RevisionId != identidad.RevisionId
                || actual.VersionConfiguracion != versionConfiguracion)
            {
                return;
            }
            var siguiente = actual with { Puestos = actual.Puestos.SetItems(puestos) };
            if (entornos.TryUpdate(identidad.OficinaId, siguiente, actual))
            {
                return;
            }
        }
    }

    public void Liberar(Guid oficina)
    {
        entornos.TryRemove(oficina, out _);
    }
}
