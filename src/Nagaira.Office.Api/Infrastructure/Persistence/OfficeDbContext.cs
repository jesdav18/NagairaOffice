using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Infrastructure.Persistence;

namespace Nagaira.Office.Infrastructure.Persistence;

public sealed class OfficeDbContext(DbContextOptions<OfficeDbContext> options) : DbContext(options)
{
    public DbSet<Oficina> Oficinas => Set<Oficina>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OficinaConfiguration).Assembly);
    }
}
