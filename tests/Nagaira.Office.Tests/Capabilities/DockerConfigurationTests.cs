using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class DockerConfigurationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PerfilSinCredencialConservaImagenYLimites(bool omitirNulos)
    {
        var datos = new EntornoEjecucionDatos("local", "Docker local", "DOCKER",
            "{\"imagen\":\"sha256:test\"}", null, 1500, 536870912, 104857600,
            32, 120, "{\"modo\":\"SIN_RED\"}", "{\"raiz\":\"/workspace\"}",
            "{\"acciones\":[\"leer\"],\"comandos\":[]}", "{}", "REANUDABLE", 86400);
        var documento = JsonSerializer.Serialize(new
        {
            DockerWorker = new
            {
                ImagenesAutorizadas = new[] { "sha256:test" },
                Perfiles = new[] { new { Id = "local", Nombre = "Docker local", Datos = datos } }
            }
        }, new JsonSerializerOptions
        {
            DefaultIgnoreCondition = omitirNulos ? JsonIgnoreCondition.WhenWritingNull : JsonIgnoreCondition.Never
        });
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(documento));
        var configuration = new ConfigurationBuilder().AddJsonStream(stream).Build();
        var options = configuration.GetSection("DockerWorker").Get<DockerWorkerOptions>();
        Assert.NotNull(options);
        var perfil = Assert.Single(options.Perfiles);
        Assert.Equal("Docker local", perfil.Nombre);
        Assert.Equal(datos, perfil.Datos);
        var entorno = EntornoEjecucion.Crear(Guid.NewGuid(), Guid.NewGuid(), perfil.Datos, DateTimeOffset.UtcNow);
        Assert.Equal(1500, entorno.LimiteCpuMillicores);
        Assert.Null(entorno.CredencialId);
        Assert.Contains(JsonDocker.Leer<ConfiguracionDocker>(perfil.Datos.Configuracion).Imagen, options.ImagenesAutorizadas);
    }
}
