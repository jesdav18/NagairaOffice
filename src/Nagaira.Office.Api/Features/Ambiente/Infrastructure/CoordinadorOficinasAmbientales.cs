using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class CoordinadorOficinasAmbientales
{
    private readonly object sincronizacion = new();
    private readonly HashSet<Guid> oficinas = [];
    private readonly ConfiguracionAnfitrionAmbiental configuracion;
    private readonly SemaphoreSlim concurrencia;

    public CoordinadorOficinasAmbientales(ConfiguracionAnfitrionAmbiental configuracion)
    {
        configuracion.Validar();
        this.configuracion = configuracion;
        concurrencia = new SemaphoreSlim(configuracion.MaxOficinasConcurrentes);
    }

    public IPropiedadOficinaAmbiental ReservarOficina(Guid oficina)
    {
        ReglasRegistro.Requerir(oficina != Guid.Empty, "La oficina es obligatoria.");
        lock (sincronizacion)
        {
            if (oficinas.Contains(oficina))
            {
                throw new DomainConflictException("La oficina ya tiene un propietario ambiental en este anfitrion.");
            }
            ReglasRegistro.Requerir(oficinas.Count < configuracion.MaxOficinasActivas, "El anfitrion alcanzo su capacidad de oficinas activas.");
            oficinas.Add(oficina);
        }
        return new PropiedadOficina(this, oficina);
    }

    private sealed class PropiedadOficina(CoordinadorOficinasAmbientales propietario, Guid oficina) : IPropiedadOficinaAmbiental
    {
        private readonly SemaphoreSlim secuencia = new(1);
        private bool liberada;

        public async Task EjecutarAsync(Func<CancellationToken, Task> paso, CancellationToken ct)
        {
            await secuencia.WaitAsync(ct);
            try
            {
                ObjectDisposedException.ThrowIf(liberada, this);
                await propietario.concurrencia.WaitAsync(ct);
                try
                {
                    await paso(ct);
                }
                finally
                {
                    propietario.concurrencia.Release();
                }
            }
            finally
            {
                secuencia.Release();
            }
        }

        public async ValueTask DisposeAsync()
        {
            await secuencia.WaitAsync();
            try
            {
                if (!liberada)
                {
                    liberada = true;
                    lock (propietario.sincronizacion)
                    {
                        propietario.oficinas.Remove(oficina);
                    }
                }
            }
            finally
            {
                secuencia.Release();
            }
        }
    }
}
