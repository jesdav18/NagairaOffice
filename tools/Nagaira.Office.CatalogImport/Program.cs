using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.CatalogoGrafico.Domain;
using Nagaira.Office.Features.CatalogoGrafico.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;

var root = Path.GetFullPath("src/Nagaira.Office.Api");
var environment = new CatalogEnvironment(root);
var config = new ConfigurationBuilder().SetBasePath(root).AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", optional:true).AddEnvironmentVariables().Build();
var options = Options.Create(config.GetSection("CatalogoGrafico").Get<CatalogoOptions>() ?? new());
var validator = new ValidadorGrafico(options);
var storage = new AlmacenGrafico(options, environment);
var packageArgument = Array.IndexOf(args, "--package");
if (packageArgument >= 0 && (packageArgument + 1 == args.Length || args[packageArgument + 1].StartsWith("--")))
    throw new InvalidOperationException("Indique la ruta del manifiesto despues de --package.");
var manifestPath = packageArgument >= 0 ? Path.GetFullPath(args[packageArgument + 1]) : Path.Combine(environment.WebRootPath,"scene/resources.json");
var packageRoot = packageArgument >= 0 ? Path.GetDirectoryName(manifestPath)! : environment.WebRootPath;
var manifest = JsonNode.Parse(await File.ReadAllTextAsync(manifestPath))!;
var pending = new List<(Guid Id, RecursoGrafico Resource, VersionRecursoGrafico Version, byte[] Bytes)>();
foreach(var entry in manifest["resources"]!.AsArray()) {
    var uri = entry!["uri"]!.GetValue<string>();
    var file = Path.GetFullPath(uri.TrimStart('/').Replace('/',Path.DirectorySeparatorChar),packageRoot);
    if(!file.StartsWith(packageRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Archivo fuera del paquete.");
    var bytes = await File.ReadAllBytesAsync(file);
    var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
    if(hash != entry["sha256"]!.GetValue<string>()) throw new InvalidOperationException("Hash incorrecto: "+uri);
    var type = entry["type"]!.GetValue<string>();
    var report = validator.Validar(bytes,type);
    var metadata = JsonNode.Parse(report.ManifiestoJson)!;
    if(type=="OBJETO") metadata["pivote"] = entry["pivot"]!.DeepClone();
    metadata["origen"] = entry["source"]!.GetValue<string>();
    var resource = RecursoGrafico.Crear(entry["name"]!.GetValue<string>(),CategoriaRecurso.Crear(entry["category"]!.GetValue<string>(), null),type,null,DateTimeOffset.UtcNow);
    var id = Guid.Parse(entry["catalogVersionId"]!.GetValue<string>());
    var author = entry["author"]?.GetValue<string>() ?? "Poly Haven; fuente: " + entry["source"]!.GetValue<string>();
    var review = JsonNode.Parse(report.InformeJson)!;
    review["revisionVisual"] = "Revisado para uso en la oficina; acabado sujeto a aprobacion del usuario.";
    var version = VersionRecursoGrafico.Crear(id,resource.Id,1,hash,report.Mime,bytes.Length,metadata.ToJsonString(),review.ToJsonString(),entry["license"]!.GetValue<string>(),author,DateTimeOffset.UtcNow);
    version.Publicar(true);
    pending.Add((id,resource,version,bytes));
    Console.WriteLine("Validado: "+resource.Nombre);
}
if(!args.Contains("--apply")) {Console.WriteLine("Validacion completa. Use --apply para incorporar los recursos revisados al catalogo global.");return;}
await using var db = new OfficeDbContext(new DbContextOptionsBuilder<OfficeDbContext>().UseNpgsql(config.GetConnectionString("Office")).Options);
await using var transaction = await db.Database.BeginTransactionAsync();
await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(781342890)");
foreach(var item in pending) {
    var existing = await db.Set<VersionRecursoGrafico>().SingleOrDefaultAsync(v=>v.Id==item.Id);
    if(existing is not null) {
        if(existing.Hash!=item.Version.Hash)throw new InvalidOperationException("La version existente no coincide con el paquete.");
        var owner=await db.Set<RecursoGrafico>().SingleAsync(r=>r.Id==existing.RecursoId);
        if(owner.OficinaPropietariaId.HasValue)throw new InvalidOperationException("La version pertenece a una oficina privada.");
        await using var stream=await storage.AbrirAsync(existing.ClaveAlmacenamiento,default);
        if(Convert.ToHexStringLower(await SHA256.HashDataAsync(stream))!=existing.Hash)throw new InvalidOperationException("Archivo almacenado inconsistente.");
        Console.WriteLine("Ya registrado: "+owner.Nombre);continue;
    }
    try {await using var stream=await storage.AbrirAsync(item.Version.ClaveAlmacenamiento,default);if(Convert.ToHexStringLower(await SHA256.HashDataAsync(stream))!=item.Version.Hash)throw new InvalidOperationException("Archivo previo inconsistente.");}
    catch(Nagaira.Office.Features.Shared.Domain.ResourceNotFoundException){await storage.GuardarAsync(item.Version.ClaveAlmacenamiento,item.Bytes,default);}
    var replacement = manifest["resources"]!.AsArray().Single(e => e!["catalogVersionId"]!.GetValue<string>() == item.Id.ToString())?["replacesCatalogVersionId"]?.GetValue<string>();
    if (replacement is not null) {
        var previous = await db.Set<VersionRecursoGrafico>().SingleAsync(v => v.Id == Guid.Parse(replacement));
        var owner = await db.Set<RecursoGrafico>().SingleAsync(r => r.Id == previous.RecursoId);
        if (owner.OficinaPropietariaId.HasValue || owner.Tipo != item.Resource.Tipo || owner.Nombre != item.Resource.Nombre)
            throw new InvalidOperationException("El reemplazo debe pertenecer al mismo recurso global y tipo.");
        var number = await db.Set<VersionRecursoGrafico>().Where(v => v.RecursoId == owner.Id).MaxAsync(v => v.Numero) + 1;
        var next = VersionRecursoGrafico.Crear(item.Id, owner.Id, number, item.Version.Hash, item.Version.Mime, item.Version.Bytes, item.Version.ManifiestoJson, item.Version.InformeJson, item.Version.Licencia, item.Version.Autor, DateTimeOffset.UtcNow);
        next.Publicar(true); db.Add(next);
        Console.WriteLine("Nueva version: " + owner.Nombre); continue;
    }
    var categoryName = item.Resource.Categoria.ToLower();
    var category = db.Set<CategoriaRecurso>().Local.SingleOrDefault(c => c.OficinaPropietariaId == null && c.Nombre.ToLower() == categoryName)
        ?? await db.Set<CategoriaRecurso>().SingleOrDefaultAsync(c => c.OficinaPropietariaId == null && c.Nombre.ToLower() == categoryName);
    if (category is not null) item.Resource.AsignarCategoria(category);
    db.Add(item.Resource);db.Add(item.Version);
    Console.WriteLine("Incorporando: "+item.Resource.Nombre);
}
await db.SaveChangesAsync();await transaction.CommitAsync();
Console.WriteLine("Catalogo global actualizado. Recursos del paquete: "+pending.Count);

sealed class CatalogEnvironment(string root) : IWebHostEnvironment {
 public string WebRootPath {get;set;}=Path.Combine(root,"wwwroot");
 public IFileProvider WebRootFileProvider {get;set;}=new NullFileProvider();
 public string ApplicationName {get;set;}="Nagaira.Office.CatalogImport";
 public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
 public string ContentRootPath {get;set;}=root;
 public string EnvironmentName {get;set;}="Development";
}
