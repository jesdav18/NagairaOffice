using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.CatalogoGrafico.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.CatalogoGrafico.Application;

public sealed class CatalogoAppService(ICatalogoRepository repository, IAccesoCatalogo acceso, IAlmacenGrafico almacen,
    IValidadorGrafico validador, IOptions<CatalogoOptions> options, TimeProvider clock, IContextoCatalogo contexto, IVariantesGraficas variantes) : ICatalogoAppService
{
    public async Task<IReadOnlyList<CategoriaRecursoDto>> CategoriasAsync(Guid? oficina, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        return (await repository.CategoriasAsync(oficina, ct)).Select(c => new CategoriaRecursoDto(c.Id, c.Nombre, c.OficinaPropietariaId)).ToArray();
    }
    public async Task<CategoriaRecursoDto> CrearCategoriaAsync(GuardarCategoriaDto datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(datos.OficinaId, true, ct);
        var categoria = CategoriaRecurso.Crear(datos.Nombre, datos.OficinaId);
        await repository.AgregarCategoriaAsync(categoria, ct);
        return new(categoria.Id, categoria.Nombre, categoria.OficinaPropietariaId);
    }
    public async Task<CategoriaRecursoDto> RenombrarCategoriaAsync(Guid id, GuardarCategoriaDto datos, CancellationToken ct)
    {
        var categoria = await repository.CategoriaAsync(id, ct) ?? throw new ResourceNotFoundException("Categoria no encontrada.");
        await acceso.ExigirAsync(categoria.OficinaPropietariaId, true, ct);
        if (datos.OficinaId != categoria.OficinaPropietariaId) throw new DomainValidationException("No se puede cambiar el alcance de la categoria.");
        categoria.Renombrar(datos.Nombre);
        await repository.GuardarAsync(ct);
        return new(categoria.Id, categoria.Nombre, categoria.OficinaPropietariaId);
    }
    private async Task<CategoriaRecurso> CategoriaParaRecurso(Guid id, Guid? oficina, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        var categoria = await repository.CategoriaAsync(id, ct) ?? throw new DomainValidationException("Seleccione una categoria existente.");
        if (categoria.OficinaPropietariaId.HasValue && categoria.OficinaPropietariaId != oficina) throw new AccesoDenegadoException("Categoria de otra oficina.");
        return categoria;
    }
    public Task<ConfiguracionCatalogoDto> ConfiguracionAsync(CancellationToken ct) => contexto.ObtenerAsync(ct);
    public async Task<IReadOnlyList<RecursoGraficoDto>> ListarAsync(Guid? oficina, int pagina, CancellationToken ct, string? tipo = null)
    {
        if (pagina < 0 || pagina > int.MaxValue / options.Value.TamanoPagina) throw new DomainValidationException("Pagina invalida.");
        if (tipo is not null && tipo is not ("OBJETO" or "PERSONAJE" or "TEXTURA" or "FOTO" or "DECORACION")) throw new DomainValidationException("Tipo de recurso invalido.");
        await acceso.ExigirAsync(oficina, false, ct);
        var recursos = await repository.ListarAsync(oficina, pagina, options.Value.TamanoPagina, ct, tipo);
        var result = new List<RecursoGraficoDto>();
        foreach (var recurso in recursos) result.Add(await MapearAsync(recurso, ct));
        return result;
    }
    public async Task<RecursoGraficoDto> ImportarAsync(ImportarRecursoDto datos, Stream archivo, CancellationToken ct)
    {
        var recurso = datos.RecursoId.HasValue ? await ObtenerRecurso(datos.RecursoId.Value, ct) : RecursoGrafico.Crear(datos.Nombre, await CategoriaParaRecurso(datos.CategoriaId, datos.OficinaId, ct), datos.Tipo, datos.OficinaId, clock.GetUtcNow());
        await acceso.ExigirAsync(recurso.OficinaPropietariaId, true, ct);
        if (datos.RecursoId.HasValue && datos.CategoriaId != recurso.CategoriaId) throw new DomainValidationException("Una version no puede cambiar la categoria del recurso.");
        if (!recurso.Activo) throw new DomainConflictException("El recurso esta archivado.");
        if (recurso.Tipo != datos.Tipo || recurso.OficinaPropietariaId != datos.OficinaId) throw new DomainValidationException("Una version no puede cambiar el tipo ni el propietario del recurso.");
        if (!datos.ConfirmaEstandar) throw new DomainValidationException("Confirme unidades en metros, eje Y, frente +Z y derechos de uso.");
        using var buffer = new MemoryStream();
        var bloque = new byte[81920];
        int leidos;
        while ((leidos = await archivo.ReadAsync(bloque, ct)) > 0)
        {
            if (buffer.Length + leidos > options.Value.MaxArchivoBytes) throw new DomainValidationException("El archivo supera el limite configurado.");
            await buffer.WriteAsync(bloque.AsMemory(0, leidos), ct);
        }
        var bytes = buffer.ToArray();
        var informe = validador.Validar(bytes, recurso.Tipo);
        var versiones = await repository.VersionesAsync(recurso.Id, ct);
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        if (versiones.Any(x => x.Hash == hash)) throw new DomainConflictException("Este archivo ya existe en el recurso.");
        var version = VersionRecursoGrafico.Crear(Guid.NewGuid(), recurso.Id, versiones.Select(x => x.Numero).DefaultIfEmpty().Max() + 1,
            hash, informe.Mime, bytes.Length, informe.ManifiestoJson, informe.InformeJson, datos.Licencia, datos.Autor, clock.GetUtcNow());
        await almacen.GuardarAsync(version.ClaveAlmacenamiento, bytes, ct);
        await repository.AgregarAsync(recurso, version, !datos.RecursoId.HasValue, ct);
        return await MapearAsync(recurso, ct);
    }
    public async Task PublicarAsync(Guid version, bool revisado, CancellationToken ct)
    {
        var item = await ObtenerVersion(version, ct);
        var recurso = await ObtenerRecurso(item.RecursoId, ct);
        await acceso.ExigirAsync(recurso.OficinaPropietariaId, true, ct);
        if (!recurso.Activo) throw new DomainConflictException("El recurso esta archivado.");
        item.Publicar(revisado);
        await repository.GuardarAsync(ct);
    }
    public async Task ArchivarAsync(Guid recurso, CancellationToken ct)
    {
        var item = await ObtenerRecurso(recurso, ct);
        await acceso.ExigirAsync(item.OficinaPropietariaId, true, ct);
        item.Archivar();
        await repository.GuardarAsync(ct);
    }
    public async Task<ArchivoGrafico> ArchivoAsync(Guid version, CancellationToken ct, string? variante = null)
    {
        var item = await ObtenerVersion(version, ct);
        var recurso = await ObtenerRecurso(item.RecursoId, ct);
        await acceso.ExigirAsync(recurso.OficinaPropietariaId, item.EstadoValidacion != "PUBLICADA", ct);
        if (variante is not null) return await variantes.AbrirAsync(item.Hash, variante, ct);
        return new(await almacen.AbrirAsync(item.ClaveAlmacenamiento, ct), item.Mime, item.Hash);
    }
    private async Task<RecursoGrafico> ObtenerRecurso(Guid id, CancellationToken ct) => await repository.RecursoAsync(id, ct) ?? throw new ResourceNotFoundException("Recurso no encontrado.");
    private async Task<VersionRecursoGrafico> ObtenerVersion(Guid id, CancellationToken ct) => await repository.VersionAsync(id, ct) ?? throw new ResourceNotFoundException("Version no encontrada.");
    private async Task<RecursoGraficoDto> MapearAsync(RecursoGrafico recurso, CancellationToken ct) => new(recurso.Id, recurso.Nombre, recurso.Categoria, recurso.Tipo, recurso.Alcance,
        recurso.OficinaPropietariaId, (await repository.VersionesAsync(recurso.Id, ct)).Select(v => new VersionGraficaDto(v.Id, v.Numero, v.Hash, v.Mime, v.Bytes, v.EstadoValidacion, v.ManifiestoJson, v.InformeJson, v.Licencia, v.Autor)).ToArray(), recurso.CategoriaId);
}
