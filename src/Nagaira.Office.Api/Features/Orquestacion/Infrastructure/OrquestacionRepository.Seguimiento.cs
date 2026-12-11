using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    public async Task<object> EnviarSeguimiento(Guid oficina, Guid usuario, Guid id,
        EnviarSeguimiento datos, CancellationToken ct)
    {
        ReglasRegistro.Identificador(datos.Id, nameof(datos.Id));
        ReglasRegistro.Texto(datos.Texto, nameof(datos.Texto));
        await UsuarioActivo(oficina, usuario, ct);
        var conversacion = await Propia(oficina, usuario, id, ct);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await Bloquear(conversacion.Id, ct);
        db.ChangeTracker.Clear();
        conversacion = await Propia(oficina, usuario, id, ct);
        var clave = "seguimiento-usuario:" + datos.Id;
        var texto = datos.Texto.Trim();
        var existente = await db.Set<Mensaje>().AsNoTracking().SingleOrDefaultAsync(mensaje =>
            mensaje.ConversacionId == conversacion.Id && mensaje.ClaveOperacion == clave, ct);
        if (existente is not null)
        {
            Exigir(existente.UsuarioEmisorId == usuario && existente.Contenido == texto,
                "El identificador del mensaje ya fue utilizado con otro contenido.");
            return new { existente.Id, existente.FechaEnvio };
        }

        var solicitud = conversacion.SolicitudId.HasValue
            ? await db.Set<Solicitud>().SingleAsync(item => item.Id == conversacion.SolicitudId, ct)
            : null;
        seguimientoConversacion.Validar(datos.Id, texto, conversacion, solicitud);
        var destinatario = solicitud!.AgenteOrquestadorId!.Value;
        await Permiso(oficina, destinatario, "ORQUESTAR", ct);
        var mensaje = await Mensaje(conversacion, null, usuario, destinatario, null, null,
            "SEGUIMIENTO", texto, clave, ct);
        solicitud.RegistrarCambioOrquestacion(Ahora);
        await db.SaveChangesAsync(ct);
        await Programar(conversacion, destinatario, null, "COORDINACION", clave, ct);
        await transaccion.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return new { mensaje.Id, mensaje.FechaEnvio };
    }
}
