using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.CatalogoGrafico.Infrastructure;

public sealed class ValidadorGrafico(IOptions<CatalogoOptions> options) : IValidadorGrafico
{
    private CatalogoOptions Limites => options.Value;
    private sealed record Vista(int Offset, int Length, int Stride);
    private sealed record Accesor(int Offset, int Stride, int Count, int Component, int Components);
    public InformeGrafico Validar(byte[] bytes, string tipo)
    {
        if (bytes.Length == 0 || bytes.Length > Limites.MaxArchivoBytes) throw Error("Tamano de archivo no permitido.");
        try
        {
            if (tipo is "FOTO" or "TEXTURA")
            {
                var imagen = Imagen(bytes);
                return new(imagen.Mime, JsonSerializer.Serialize(new { esquema = 1, ancho = imagen.Width, alto = imagen.Height }),
                    JsonSerializer.Serialize(new { validacion = "Firma, dimensiones y estructura de imagen", revisionVisual = "Pendiente" }));
            }
            return Glb(bytes, tipo);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or ArgumentOutOfRangeException or OverflowException or FormatException)
        { throw Error("El archivo no cumple el formato compatible. Exporte GLB 2.0 autocontenido sin compresion, o PNG/JPEG."); }
    }
    private InformeGrafico Glb(byte[] bytes, string tipo)
    {
        if (bytes.Length < 28 || U32(bytes, 0) != 0x46546c67 || U32(bytes, 4) != 2 || U32(bytes, 8) != bytes.Length) throw Error("Se requiere un archivo GLB 2.0 valido.");
        var jsonLength = checked((int)U32(bytes, 12));
        if (jsonLength <= 0 || jsonLength % 4 != 0 || U32(bytes, 16) != 0x4e4f534a || 20L + jsonLength + 8 > bytes.Length) throw Error("Cabecera GLB invalida.");
        var binOffset = 28 + jsonLength;
        var binLength = checked((int)U32(bytes, 20 + jsonLength));
        if (U32(bytes, 24 + jsonLength) != 0x004e4942 || binLength % 4 != 0 || (long)binOffset + binLength != bytes.Length) throw Error("GLB debe contener JSON y un unico bloque binario.");
        using var doc = JsonDocument.Parse(bytes.AsMemory(20, jsonLength), new JsonDocumentOptions { MaxDepth = 64 });
        var root = doc.RootElement;
        if (root.GetProperty("asset").GetProperty("version").GetString() != "2.0") throw Error("Version glTF incompatible.");
        RevisarJson(root);
        var buffers = Array(root, "buffers");
        if (buffers.Length != 1 || I(buffers[0], "byteLength") > binLength || I(buffers[0], "byteLength") < binLength - 3) throw Error("Buffer GLB invalido.");
        var views = Array(root, "bufferViews").Select(v =>
        {
            var offset = I(v, "byteOffset", 0); var length = I(v, "byteLength"); var stride = I(v, "byteStride", 0);
            if (I(v, "buffer") != 0 || offset < 0 || length <= 0 || (long)offset + length > I(buffers[0], "byteLength") || stride < 0 || stride > 252 || (stride != 0 && stride % 4 != 0)) throw Error("Vista binaria fuera de rango.");
            return new Vista(binOffset + offset, length, stride);
        }).ToArray();
        long valores = 0;
        var accessors = Array(root, "accessors").Select(a =>
        {
            if (a.TryGetProperty("sparse", out _)) throw Error("Exporte accesores completos, sin sparse.");
            var view = views[I(a, "bufferView")];
            var component = I(a, "componentType");
            var width = component switch { 5120 or 5121 => 1, 5122 or 5123 => 2, 5125 or 5126 => 4, _ => throw Error("Componente incompatible.") };
            var components = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16, _ => throw Error("Tipo de accesor incompatible.") };
            if (components == 16 && component != 5126) throw Error("Matrices deben usar float.");
            var count = I(a, "count"); var offset = I(a, "byteOffset", 0); var stride = view.Stride == 0 ? width * components : view.Stride;
            valores += (long)count * components;
            if (valores > Limites.MaxValoresAccesores) throw Error("El total de datos de geometria y animacion supera el presupuesto.");
            if (count <= 0 || count > Limites.MaxTriangulos * 3L || offset < 0 || offset % width != 0 || stride < width * components || offset + (long)(count - 1) * stride + width * components > view.Length) throw Error("Accesor fuera de rango o presupuesto.");
            if (component == 5126)
                for (var n = 0; n < count; n++) for (var c = 0; c < components; c++)
                    if (!float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(view.Offset + offset + n * stride + c * width, 4)))) throw Error("Valores numericos no finitos.");
            return new Accesor(view.Offset + offset, stride, count, component, components);
        }).ToArray();
        long pixels = 0;
        foreach (var image in Array(root, "images"))
        {
            var view = views[I(image, "bufferView")];
            var info = Imagen(bytes.AsSpan(view.Offset, view.Length));
            if (image.GetProperty("mimeType").GetString() != info.Mime) throw Error("Tipo de imagen interna incorrecto.");
            pixels += (long)info.Width * info.Height;
            if (pixels > Limites.MaxPixelesTotales) throw Error("El total de texturas supera el presupuesto.");
        }
        var images = Array(root, "images");
        foreach (var texture in Array(root, "textures"))
            if (I(texture, "source") < 0 || I(texture, "source") >= images.Length) throw Error("Textura sin imagen valida.");
        var meshes = Array(root, "meshes");
        if (meshes.Length == 0) throw Error("El modelo no contiene mallas.");
        var triangles = new long[meshes.Length];
        var bounds = new (Vector3 Min, Vector3 Max)[meshes.Length];
        for (var m = 0; m < meshes.Length; m++)
        {
            var min = new Vector3(float.PositiveInfinity); var max = new Vector3(float.NegativeInfinity);
            foreach (var primitive in Array(meshes[m], "primitives"))
            {
                if (I(primitive, "mode", 4) != 4) throw Error("Solo se admiten mallas trianguladas.");
                var position = accessors[primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
                if (position.Component != 5126 || position.Components != 3) throw Error("Posiciones deben ser VEC3 float.");
                foreach (var attribute in primitive.GetProperty("attributes").EnumerateObject())
                    if (accessors[attribute.Value.GetInt32()].Count != position.Count) throw Error("Atributos de malla incompatibles.");
                if (primitive.TryGetProperty("material", out var material) && (material.GetInt32() < 0 || material.GetInt32() >= Array(root, "materials").Length)) throw Error("Material inexistente.");
                var vertices = position.Count;
                if (primitive.TryGetProperty("indices", out var index))
                {
                    var indices = accessors[index.GetInt32()];
                    if (indices.Components != 1 || indices.Component is not (5121 or 5123 or 5125)) throw Error("Indices incompatibles.");
                    vertices = indices.Count;
                    for (var n = 0; n < indices.Count; n++)
                    {
                        var start = indices.Offset + n * indices.Stride;
                        var value = indices.Component switch { 5121 => bytes[start], 5123 => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(start, 2)), _ => U32(bytes, start) };
                        if (value >= position.Count) throw Error("Indice fuera de la malla.");
                    }
                }
                if (vertices % 3 != 0) throw Error("Triangulacion incompleta.");
                triangles[m] += vertices / 3;
                for (var n = 0; n < position.Count; n++)
                {
                    var start = position.Offset + n * position.Stride;
                    var v = new Vector3(F32(bytes, start), F32(bytes, start + 4), F32(bytes, start + 8));
                    min = Vector3.Min(min, v); max = Vector3.Max(max, v);
                }
            }
            bounds[m] = (min, max);
        }
        var nodes = Array(root, "nodes");
        if (nodes.Length == 0 || nodes.Length > Limites.MaxNodos) throw Error("Cantidad de nodos fuera del presupuesto.");
        var seen = new HashSet<int>();
        var globalMin = new Vector3(float.PositiveInfinity); var globalMax = new Vector3(float.NegativeInfinity);
        long total = 0;
        void Visit(int index, Matrix4x4 parent)
        {
            if (index < 0 || index >= nodes.Length || !seen.Add(index)) throw Error("Jerarquia ciclica o nodo repetido.");
            var node = nodes[index];
            Matrix4x4 local;
            if (node.TryGetProperty("matrix", out var matrix))
            {
                var a = matrix.EnumerateArray().Select(x => x.GetSingle()).ToArray();
                if (a.Length != 16) throw Error("Matriz invalida.");
                local = new(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8], a[9], a[10], a[11], a[12], a[13], a[14], a[15]);
            }
            else
            {
                var scale = V(node, "scale", Vector3.One); var translation = V(node, "translation", Vector3.Zero);
                var rotation = Quaternion.Identity;
                if (node.TryGetProperty("rotation", out var r)) { var a = r.EnumerateArray().Select(x => x.GetSingle()).ToArray(); if (a.Length != 4) throw Error("Rotacion invalida."); rotation = new(a[0], a[1], a[2], a[3]); }
                local = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(translation);
            }
            var world = local * parent;
            if (node.TryGetProperty("mesh", out var mesh))
            {
                var b = bounds[mesh.GetInt32()]; total += triangles[mesh.GetInt32()];
                for (var corner = 0; corner < 8; corner++)
                {
                    var point = Vector3.Transform(new Vector3((corner & 1) == 0 ? b.Min.X : b.Max.X, (corner & 2) == 0 ? b.Min.Y : b.Max.Y, (corner & 4) == 0 ? b.Min.Z : b.Max.Z), world);
                    globalMin = Vector3.Min(globalMin, point); globalMax = Vector3.Max(globalMax, point);
                }
            }
            foreach (var child in Array(node, "children")) Visit(child.GetInt32(), world);
        }
        var scenes = Array(root, "scenes");
        if (scenes.Length != 1) throw Error("Exporte una unica escena por recurso.");
        if (I(root, "scene", 0) != 0) throw Error("Escena principal invalida.");
        foreach (var node in Array(scenes[0], "nodes")) Visit(node.GetInt32(), Matrix4x4.Identity);
        if (total == 0 || total > Limites.MaxTriangulos) throw Error("La escena supera el presupuesto de triangulos o esta vacia.");
        var size = globalMax - globalMin;
        if (!float.IsFinite(size.Length()) || size.Length() <= 0 || size.Length() > Limites.MaxDimensionMetros) throw Error("Dimensiones fuera del estandar en metros.");
        var animations = Array(root, "animations").Select((a, i) => new { indice = i, nombre = a.TryGetProperty("name", out var n) && !string.IsNullOrWhiteSpace(n.GetString()) ? n.GetString() : "Clip " + (i + 1) }).ToArray();
        if (animations.Select(a => a.nombre).Distinct(StringComparer.Ordinal).Count() != animations.Length) throw Error("Los nombres de las animaciones deben ser unicos dentro del recurso.");
        if (tipo == "PERSONAJE" && (animations.Length == 0 || Array(root, "skins").Length == 0)) throw Error("Un personaje requiere esqueleto y al menos un clip de animacion.");
        foreach (var skin in Array(root, "skins"))
        {
            foreach (var joint in Array(skin, "joints")) if (joint.GetInt32() < 0 || joint.GetInt32() >= nodes.Length) throw Error("Hueso inexistente.");
            if (skin.TryGetProperty("inverseBindMatrices", out var inverse) && accessors[inverse.GetInt32()].Components != 16) throw Error("Matrices de esqueleto invalidas.");
        }
        foreach (var animation in Array(root, "animations"))
        {
            var samplers = Array(animation, "samplers");
            if (samplers.Length == 0 || Array(animation, "channels").Length == 0) throw Error("Clip sin canales de animacion.");
            foreach (var channel in Array(animation, "channels"))
            {
                var sampler = samplers[I(channel, "sampler")];
                var input = accessors[I(sampler, "input")]; var output = accessors[I(sampler, "output")];
                if (input.Component != 5126 || input.Components != 1 || output.Component != 5126) throw Error("Accesores de animacion incompatibles.");
                var previous = -1f;
                for (var n = 0; n < input.Count; n++)
                {
                    var time = F32(bytes, input.Offset + n * input.Stride);
                    if (time < 0 || time <= previous) throw Error("Los tiempos del clip deben ser crecientes.");
                    previous = time;
                }
                var target = channel.GetProperty("target"); var targetIndex = I(target, "node");
                if (!seen.Contains(targetIndex)) throw Error("La animacion apunta fuera de la escena.");
                var path = target.GetProperty("path").GetString();
                var expected = path switch { "translation" or "scale" => 3, "rotation" => 4, "weights" => 1, _ => throw Error("Canal de animacion no compatible.") };
                var interpolation = sampler.TryGetProperty("interpolation", out var interpolationValue) ? interpolationValue.GetString() : "LINEAR";
                if (interpolation is not ("LINEAR" or "STEP" or "CUBICSPLINE")) throw Error("Interpolacion incompatible.");
                var multiplicador = interpolation == "CUBICSPLINE" ? 3L : 1L;
                if (path == "weights")
                {
                    var mesh = meshes[I(nodes[targetIndex], "mesh")];
                    multiplicador *= Array(Array(mesh, "primitives")[0], "targets").Length;
                }
                if (output.Components != expected || output.Count != input.Count * multiplicador) throw Error("Cantidad de muestras incompatible con el clip.");
            }
        }
        return new("model/gltf-binary", JsonSerializer.Serialize(new { esquema = 1, unidades = "metros", ejeVertical = "Y", frente = "+Z", triangulos = total,
            dimensiones = new[] { size.X, size.Y, size.Z }, minimo = new[] { globalMin.X, globalMin.Y, globalMin.Z }, maximo = new[] { globalMax.X, globalMax.Y, globalMax.Z },
            espacio = EspacioModularGlb.Leer(root, globalMin, globalMax), pivote = new[] { 0, 0, 0 }, animaciones = animations, puntosInteraccion = System.Array.Empty<object>() }),
            JsonSerializer.Serialize(new { validacion = "GLB autocontenido, rangos binarios, geometria, jerarquia y presupuestos", revisionVisual = "Pendiente: escala, frente, pivote, materiales y estilo", animaciones = "Compatibilidad de acciones se configura en fase 3" }));
    }
    private void RevisarJson(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name == "uri") throw Error("No se admiten URI ni dependencias externas. Incruste imagenes y buffers en el GLB.");
                if (property.Name == "extensions") foreach (var extension in property.Value.EnumerateObject())
                    if (!Limites.ExtensionesGlb.Contains(extension.Name)) throw Error("Extension no compatible: " + extension.Name);
                if (property.Name is "extensionsUsed" or "extensionsRequired") foreach (var extension in property.Value.EnumerateArray())
                    if (!Limites.ExtensionesGlb.Contains(extension.GetString())) throw Error("Extension no compatible: " + extension.GetString());
                RevisarJson(property.Value);
            }
        else if (element.ValueKind == JsonValueKind.Array) foreach (var item in element.EnumerateArray()) RevisarJson(item);
        else if (element.ValueKind == JsonValueKind.Number && !double.IsFinite(element.GetDouble())) throw Error("Numero no finito.");
    }
    private (string Mime, int Width, int Height) Imagen(ReadOnlySpan<byte> bytes)
    {
        int width = 0, height = 0; string mime;
        if (bytes.Length >= 33 && bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            mime = "image/png";
            if (BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(8, 4)) != 13 || !bytes.Slice(12, 4).SequenceEqual("IHDR"u8)) throw Error("PNG invalido.");
            width = BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(16, 4)); height = BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(20, 4));
            var cursor = 8; var ended = false;
            while (cursor + 12 <= bytes.Length)
            {
                var length = BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(cursor, 4));
                if (length < 0 || cursor + 12L + length > bytes.Length) throw Error("PNG truncado.");
                if (bytes.Slice(cursor + 4, 4).SequenceEqual("IEND"u8)) { ended = length == 0 && cursor + 12 == bytes.Length; break; }
                cursor += 12 + length;
            }
            if (!ended) throw Error("PNG incompleto.");
        }
        else if (bytes.Length > 4 && bytes[0] == 255 && bytes[1] == 216 && bytes[^2] == 255 && bytes[^1] == 217)
        {
            mime = "image/jpeg"; var cursor = 2;
            while (cursor + 4 < bytes.Length)
            {
                if (bytes[cursor++] != 255) throw Error("JPEG invalido.");
                while (bytes[cursor] == 255) cursor++;
                var marker = bytes[cursor++];
                if (marker is 0xda or 0xd9) break;
                var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(cursor, 2));
                if (length < 2 || cursor + length > bytes.Length) throw Error("JPEG truncado.");
                if (marker is 0xc0 or 0xc1 or 0xc2) { height = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(cursor + 3, 2)); width = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(cursor + 5, 2)); }
                cursor += length;
            }
        }
        else throw Error("Solo se admiten PNG y JPEG, verificados por contenido.");
        if (width <= 0 || height <= 0 || width > Limites.MaxTexturaLado || height > Limites.MaxTexturaLado || (long)width * height > Limites.MaxPixelesTotales) throw Error("Dimensiones de imagen fuera del presupuesto.");
        return (mime, width, height);
    }
    private static JsonElement[] Array(JsonElement item, string name) => item.TryGetProperty(name, out var value) ? value.EnumerateArray().ToArray() : [];
    private static int I(JsonElement item, string name, int fallback = -1) => item.TryGetProperty(name, out var value) ? value.GetInt32() : fallback;
    private static Vector3 V(JsonElement node, string name, Vector3 fallback)
    {
        if (!node.TryGetProperty(name, out var value)) return fallback;
        var a = value.EnumerateArray().Select(x => x.GetSingle()).ToArray();
        if (a.Length != 3) throw Error("Vector invalido.");
        return new(a[0], a[1], a[2]);
    }
    private static uint U32(byte[] data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, 4));
    private static float F32(byte[] data, int offset) => BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(offset, 4));
    private static DomainValidationException Error(string message) => new(message);
}
