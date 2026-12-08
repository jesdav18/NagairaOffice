using Microsoft.EntityFrameworkCore;
using Npgsql;
using Nagaira.Office.Tests.Router;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class CapabilitiesMigrationTests
{
    [OrchestrationPostgresFact]
    public async Task RenameConservaCredencialesYConversionConservaDenegaciones()
    {
        var office = Guid.NewGuid();
        var provider = Guid.NewGuid();
        var credential = Guid.NewGuid();
        var agent = Guid.NewGuid();
        var allowed = Guid.NewGuid();
        var denied = Guid.NewGuid();
        await using var scope = await OrquestacionPostgresTests.Scope.Create(async connection =>
        {
            var sql = $$"""
                INSERT INTO "Oficinas" ("Id","Nombre","Activo","FechaCreacion") VALUES ('{{office}}','Anterior',true,CURRENT_TIMESTAMP);
                INSERT INTO "Proveedores" ("Id","Nombre","Codigo","UrlBase","Activo","FechaCreacion") VALUES ('{{provider}}','Anterior','ANTERIOR','https://example.invalid',true,CURRENT_TIMESTAMP);
                INSERT INTO "ProveedorCredenciales" ("Id","OficinaId","ProveedorId","Nombre","SecretoReferencia","Activo","FechaRegistro") VALUES ('{{credential}}','{{office}}','{{provider}}','Existente','env:EXISTING_SECRET',true,CURRENT_TIMESTAMP);
                INSERT INTO "Agentes" ("Id","OficinaId","Nombre","Tipo","Instrucciones","Activo","FechaCreacion") VALUES ('{{agent}}','{{office}}','Anterior','GENERAL','Instrucciones',true,CURRENT_TIMESTAMP);
                INSERT INTO "Permisos" ("Id","Codigo","Nombre","Activo") VALUES ('{{allowed}}','ANTERIOR_SI','Permitido',true),('{{denied}}','ANTERIOR_NO','Denegado',true);
                INSERT INTO "AgentesPermisos" ("AgenteId","PermisoId","Permitido","FechaRegistro") VALUES ('{{agent}}','{{allowed}}',true,CURRENT_TIMESTAMP),('{{agent}}','{{denied}}',false,CURRENT_TIMESTAMP);
                """;
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        });
        var saved = await scope.Db.Set<ProveedorCredencial>().SingleAsync(x => x.Id == credential);
        Assert.Equal(provider, saved.ProveedorId);
        Assert.Equal(office, saved.OficinaId);
        Assert.Equal("env:EXISTING_SECRET", saved.SecretoReferencia);
        var rules = await scope.Db.Set<AgentePermiso>().Where(x => x.AgenteId == agent).ToArrayAsync();
        Assert.Equal(2, rules.Length);
        Assert.Equal("PERMITIDO", rules.Single(x => x.PermisoId == allowed).NivelAutorizacion);
        Assert.Equal("PROHIBIDO", rules.Single(x => x.PermisoId == denied).NivelAutorizacion);
        Assert.All(rules, x => Assert.Equal(office, x.OficinaId));
    }
}
