using SkyCD.Testing;
using SkyCD.Plugin.FileFormat.Katalog.CsvIdx;
using SkyCD.SDK.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.TestSupport;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Katalog.Tests;

public sealed class KatalogCsvIdxDetectionTests
{
    private readonly KatalogCsvIdxPlugin plugin = new();

    [Fact]
    public void CanHandleFolder_WithValidCollectionFolder_ReturnsTrue()
    {
        var fixtureDir = Path.Combine(AppContext.BaseDirectory, "Fixtures", "KatalogCollection");
        Assert.True(plugin.CanHandleFolder(fixtureDir));
    }

    [Fact]
    public void CanHandleFolder_WithNonExistentFolder_ReturnsFalse()
    {
        Assert.False(plugin.CanHandleFolder("C:\\nonexistent\\directory\\path"));
    }

    [Fact]
    public void CanHandleFolder_WithEmptyDirectory_ReturnsFalse()
    {
        using var workspace = new TestWorkspace();
        var temp = workspace.CreateDirectory("empty-katalog");

        Assert.False(plugin.CanHandleFolder(temp));
    }

    [Fact]
    public void CanHandleContent_WithKatalogIdxStream_ReturnsTrue()
    {
        var idxPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "KatalogCollection", "Backup Disk 1.idx");
        using var stream = File.OpenRead(idxPath);
        Assert.True(plugin.CanHandleContent(stream, "Backup Disk 1.idx"));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void CanHandleContent_WithUnrelatedStream_ReturnsFalse()
    {
        using var ms = new MemoryStream("Name,Size,Type\nItem,100,File\n"u8.ToArray());
        Assert.False(plugin.CanHandleContent(ms, "test.csv"));
        Assert.Equal(0, ms.Position);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadAsync_ImportsCollectionHierarchyAndMetadata(bool selectIdxFile)
    {
        var fixtureDir = Path.Combine(AppContext.BaseDirectory, "Fixtures", "KatalogCollection");
        var source = selectIdxFile ? Path.Combine(fixtureDir, "Backup Disk 1.idx") : fixtureDir;

        using var catalog = new InMemoryCatalogRepository();
        await plugin.ReadAsync(source, catalog);
        var recordStream = catalog.Items.GetAll();
        var metadata = catalog.Properties;
        var records = await recordStream.ToArrayAsync();
        var file = Assert.Single(records, record => record.Name == "project_plan.pdf");
        Assert.Equal(CatalogItemKind.File, file.Kind);
        Assert.Equal("Plan Title", file.Properties["Title"]);
        Assert.True(file.Properties.ContainsKey("SHA256"));
        var parent = Assert.Single(records, record => record.Id == file.ParentId);
        Assert.Equal(CatalogItemKind.Folder, parent.Kind);
        var section = Assert.Single(metadata);
        Assert.Equal("katalogImportSummary", section.Key);
        Assert.Equal("3.0", Assert.IsType<JsonElement>(section.Value).GetProperty("appVersion").GetString());
    }

}
