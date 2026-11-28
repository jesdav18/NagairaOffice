using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.Autenticacion.Application;
using Nagaira.Office.Features.Autenticacion.Domain;
using Nagaira.Office.Features.Usuarios.Domain.Entities;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Autenticacion.Infrastructure;

public sealed class CredencialUsuarioConfiguration : IEntityTypeConfiguration<CredencialUsuario>
{
    public void Configure(EntityTypeBuilder<CredencialUsuario> builder)
    {
        builder.ToTable("UsuariosCredenciales");
        builder.HasKey(x => x.UsuarioId);
        builder.HasIndex(x => x.EmailNormalizado).IsUnique();
        builder.HasOne<Usuario>().WithOne().HasForeignKey<CredencialUsuario>(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class PasswordUsuario : IPasswordUsuario
{
    private readonly PasswordHasher<object> hasher = new();
    private static readonly string HashInexistente = new PasswordHasher<object>().HashPassword(new object(), Guid.NewGuid().ToString());
    public string Crear(string password) => hasher.HashPassword(this, password);
    public bool Verificar(string? hash, string password) => hasher.VerifyHashedPassword(this, hash ?? HashInexistente, password) != PasswordVerificationResult.Failed;
}
public sealed class CredencialesRepository(OfficeDbContext db, TimeProvider clock) : ICredencialesRepository
{
    public Task<bool> HayUsuariosAsync(CancellationToken ct) => db.Set<CredencialUsuario>().AnyAsync(ct);
    public Task<CredencialUsuario?> BuscarAsync(string email, CancellationToken ct) => db.Set<CredencialUsuario>().AsNoTracking().SingleOrDefaultAsync(x => x.EmailNormalizado == email, ct);
    public async Task<SesionUsuario?> SesionAsync(Guid id, CancellationToken ct)
    {
        return await (from c in db.Set<CredencialUsuario>().AsNoTracking()
                      join u in db.Set<Usuario>() on c.UsuarioId equals u.Id
                      where c.UsuarioId == id && u.Activo
                      select new SesionUsuario(u.Id, u.Nombre, c.Rol, c.SelloSeguridad)).SingleOrDefaultAsync(ct);
    }
    public async Task CrearInicialAsync(AccesoDto datos, string hash, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (await HayUsuariosAsync(ct)) throw new DomainConflictException("La cuenta inicial ya existe.");
        var usuario = Usuario.Crear(new UsuarioDatos(datos.Nombre, datos.Email.Trim(), "local:" + Guid.NewGuid().ToString("N")), clock.GetUtcNow());
        db.Add(usuario);
        db.Add(CredencialUsuario.Crear(usuario.Id, datos.Email, hash, "ADMIN", true));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task CrearMiembroAsync(CrearMiembroDto datos, string hash, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var oficinas = datos.Oficinas.Distinct().ToArray();
        if (await db.Oficinas.CountAsync(x => oficinas.Contains(x.Id) && x.Activo, ct) != oficinas.Length) throw new DomainValidationException("Alguna oficina no esta disponible.");
        var cuenta = datos.Cuenta;
        var usuario = Usuario.Crear(new UsuarioDatos(cuenta.Nombre, cuenta.Email.Trim(), "local:" + Guid.NewGuid().ToString("N")), clock.GetUtcNow());
        db.Add(usuario); db.Add(CredencialUsuario.Crear(usuario.Id, cuenta.Email, hash, "USUARIO", false));
        foreach (var oficina in oficinas) db.Add(OficinaUsuario.Crear(new OficinaUsuarioDatos(oficina, usuario.Id, datos.RolOficina), clock.GetUtcNow()));
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}
