using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.CatalogoGrafico.Domain;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.CatalogoGrafico.Infrastructure;

public sealed class RecursoGraficoConfiguration : IEntityTypeConfiguration<RecursoGrafico>
{
    public void Configure(EntityTypeBuilder<RecursoGrafico> b)
    {
        b.ToTable("RecursosGraficos"); b.HasKey(x => x.Id);
        b.Ignore(x => x.Categoria);
        b.HasOne(x => x.CategoriaReferencia).WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.CategoriaReferencia).AutoInclude();
        b.HasOne<Oficina>().WithMany().HasForeignKey(x => x.OficinaPropietariaId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class VersionRecursoGraficoConfiguration : IEntityTypeConfiguration<VersionRecursoGrafico>
{
    public void Configure(EntityTypeBuilder<VersionRecursoGrafico> b)
    {
        b.ToTable("VersionesRecursosGraficos"); b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.RecursoId, x.Numero }).IsUnique();
        b.HasOne<RecursoGrafico>().WithMany().HasForeignKey(x => x.RecursoId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.EstadoValidacion).IsConcurrencyToken();
    }
}
public sealed class CategoriaRecursoConfiguration : IEntityTypeConfiguration<CategoriaRecurso>
{
    public void Configure(EntityTypeBuilder<CategoriaRecurso> b)
    {
        b.ToTable("CategoriasRecursosGraficos"); b.HasKey(x => x.Id);
        b.HasOne<Oficina>().WithMany().HasForeignKey(x => x.OficinaPropietariaId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class CatalogoRepository(OfficeDbContext db) : ICatalogoRepository
{
    public async Task<IReadOnlyList<RecursoGrafico>> ListarAsync(Guid? oficina, int pagina, int cantidad, CancellationToken ct, string? tipo = null) =>
        await db.Set<RecursoGrafico>().Where(x => x.Activo && (x.OficinaPropietariaId == null || x.OficinaPropietariaId == oficina))
            .Where(x => tipo == null || (tipo == "DECORACION" ? x.Tipo != "PERSONAJE" : x.Tipo == tipo))
            .OrderByDescending(x => x.FechaCreacion).ThenBy(x => x.Id).Skip(pagina * cantidad).Take(cantidad).ToArrayAsync(ct);
    public Task<RecursoGrafico?> RecursoAsync(Guid id, CancellationToken ct) => db.Set<RecursoGrafico>().SingleOrDefaultAsync(x => x.Id == id, ct);
    public async Task<IReadOnlyList<VersionRecursoGrafico>> VersionesAsync(Guid recurso, CancellationToken ct) => await db.Set<VersionRecursoGrafico>().Where(x => x.RecursoId == recurso).OrderByDescending(x => x.Numero).ToArrayAsync(ct);
    public Task<VersionRecursoGrafico?> VersionAsync(Guid id, CancellationToken ct) => db.Set<VersionRecursoGrafico>().SingleOrDefaultAsync(x => x.Id == id, ct);
    public async Task<IReadOnlyList<VersionRecursoGrafico>> ObtenerVersionesAsync(Guid[] ids, CancellationToken ct) =>
        await db.Set<VersionRecursoGrafico>().AsNoTracking().Where(x => ids.Contains(x.Id)).ToArrayAsync(ct);
    public async Task<IReadOnlyList<RecursoGrafico>> ObtenerRecursosAsync(Guid[] ids, CancellationToken ct) =>
        await db.Set<RecursoGrafico>().AsNoTracking().Where(x => ids.Contains(x.Id)).ToArrayAsync(ct);
    public async Task AgregarAsync(RecursoGrafico recurso, VersionRecursoGrafico version, bool nuevo, CancellationToken ct)
    { if (nuevo) db.Add(recurso); db.Add(version); await db.SaveChangesAsync(ct); }
    public async Task<IReadOnlyList<CategoriaRecurso>> CategoriasAsync(Guid? oficina, CancellationToken ct) =>
        await db.Set<CategoriaRecurso>().Where(c => c.OficinaPropietariaId == null || c.OficinaPropietariaId == oficina).OrderBy(c => c.Nombre).ThenBy(c => c.Id).ToArrayAsync(ct);
    public Task<CategoriaRecurso?> CategoriaAsync(Guid id, CancellationToken ct) => db.Set<CategoriaRecurso>().SingleOrDefaultAsync(c => c.Id == id, ct);
    public async Task AgregarCategoriaAsync(CategoriaRecurso categoria, CancellationToken ct) { db.Add(categoria); await GuardarAsync(ct); }
    public async Task GuardarAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        { throw new Nagaira.Office.Features.Shared.Domain.DomainConflictException("Ya existe una categoria con ese nombre en este alcance."); }
    }
}
