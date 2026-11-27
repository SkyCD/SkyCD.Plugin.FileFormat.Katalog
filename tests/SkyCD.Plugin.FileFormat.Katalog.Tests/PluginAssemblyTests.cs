using SkyCD.Testing;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Katalog.Tests;

public sealed class PluginAssemblyTests
{
    [Fact]
    public void AssemblyExposesPluginCapabilities()
    {
        var metadata = PluginAssemblyMetadata.Inspect(System.Reflection.Assembly.Load("SkyCD.Plugin.FileFormat.Katalog"));

        Assert.NotEmpty(metadata.CapabilityTypes);
    }
}
