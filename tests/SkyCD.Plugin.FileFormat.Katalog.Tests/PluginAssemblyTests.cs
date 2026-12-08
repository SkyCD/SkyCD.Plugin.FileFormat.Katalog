using SkyCD.SDK.Capabilities;
using SkyCD.SDK.Services;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Katalog.Tests;

public sealed class PluginAssemblyTests
{
    [Fact]
    public void AssemblyExposesPluginCapabilities()
    {
        var assembly = System.Reflection.Assembly.Load("SkyCD.Plugin.FileFormat.Katalog");

        Assert.Contains(assembly.GetExportedTypes(), type =>
            !type.IsAbstract && type.IsAssignableTo(typeof(IPluginCapability)) &&
            type.GetConstructor([typeof(IPluginTemporaryFileService)]) is not null);
    }
}
