namespace Nagaira.Office.Tests.Architecture;

public sealed class LayerDependencyTests
{
    [Fact]
    public void NucleoNoDependeDeInfraestructuraHttpOPersistencia()
    {
        var root = FindSolutionRoot();
        var features = Path.Combine(root, "src", "Nagaira.Office.Api", "Features");
        var files = Directory.EnumerateFiles(features, "*.cs", SearchOption.AllDirectories)
            .Where(file => HasLayer(file, "Domain") || HasLayer(file, "Application"))
            .ToArray();
        Assert.NotEmpty(files);

        foreach (var file in files)
        {
            var source = File.ReadAllText(file);
            Assert.DoesNotContain(".Infrastructure", source);
            Assert.DoesNotContain("Microsoft.EntityFrameworkCore", source);
            Assert.DoesNotContain("Microsoft.AspNetCore", source);
            Assert.DoesNotContain("Npgsql", source);

            if (HasLayer(file, "Domain"))
            {
                Assert.DoesNotContain(".Application", source);
            }
        }
    }

    private static bool HasLayer(string file, string layer)
    {
        return file.Split(Path.DirectorySeparatorChar).Contains(layer);
    }

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Nagaira.Office.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró la raíz de Nagaira.Office.sln.");
    }
}
