using SkyCD.Testing;
using System;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text.Json;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.FileFormat.Katalog.Sqlite;
using SkyCD.Plugin.FileFormat.Katalog.Sqlite.Exceptions;
using Xunit;
using SkyCD.Plugin.FileFormat.Katalog.Models;
using SkyCD.Plugin.FileFormat.Katalog.Sqlite.Parsing;

namespace SkyCD.Plugin.FileFormat.Katalog.Tests;

public sealed class KatalogSqliteReaderTests : IDisposable
{
    private readonly KatalogFixtureBuilder fixtures = new();
    private readonly KatalogSqlitePlugin plugin = new(TestTemporaryFiles.Instance);

    public void Dispose() => fixtures.Dispose();

    private async Task<(IReadOnlyList<CatalogItem> Records, KatalogImportSummary Summary)> ReadAsync(string path)
    {
        using var catalog = new InMemoryCatalogRepository();
        await plugin.ReadAsync(path, catalog);
        var records = catalog.Items.GetAll();
        var metadata = catalog.Properties;
        var items = await records.ToArrayAsync();
        var summary = Assert.Single(metadata);
        Assert.Equal("katalogImportSummary", summary.Key);
        return (items, Assert.IsType<JsonElement>(summary.Value).Deserialize<KatalogImportSummary>(JsonSerializerOptions.Web)!);
    }

    private static CatalogItem RecordByName(IReadOnlyList<CatalogItem> records, string name) =>
        records.Single(record => string.Equals(record.Name, name, StringComparison.Ordinal));

    [Fact]
    public async Task FullCollection_BuildsDevicesCatalogsFilesAndFolders()
    {
        var document = await ReadAsync(fixtures.CreateFullCollection());

        Assert.Equal("2.10", document.Summary.AppVersion);
        Assert.Equal(3, document.Summary.TotalDevices);
        Assert.Equal(2, document.Summary.TotalCatalogs);
        Assert.Equal(3, document.Summary.TotalFiles);

        // Catalog 10 owned by device 2 (PhotoDVD); catalog 11 standalone via file_catalog.
        var photoMedia = RecordByName(document.Records, "PhotoDVD");
        Assert.Equal(CatalogItemKind.Media, photoMedia.Kind);
        var musicMedia = RecordByName(document.Records, "MusicFiles");
        Assert.Equal(CatalogItemKind.Media, musicMedia.Kind);

        var photo = RecordByName(document.Records, "img.jpg");
        Assert.Equal(CatalogItemKind.File, photo.Kind);
        var photoParent = document.Records.Single(row => string.Equals(row.Id, photo.ParentId, StringComparison.Ordinal));
        Assert.Equal(CatalogItemKind.Folder, photoParent.Kind);
        Assert.Equal("2024", photoParent.Name);
        var photoProps = photo.Properties;
        Assert.Equal("abc123", photoProps["SHA256"]);
        Assert.Equal("image/jpeg", photoProps["MimeType"]);
        Assert.Equal("vacation", photoProps["Tags"]);
        Assert.Equal("800x600", photoProps["Dimensions"]);

        var song = RecordByName(document.Records, "song.mp3");
        var songProps = song.Properties;
        Assert.Equal("def456", songProps["SHA256"]);
        Assert.Equal("rock", songProps["Tags"]);
        Assert.Equal("Artist", songProps["Artist"]);
        Assert.Equal("180.5", songProps["AudioDuration"]);
    }

    [Fact]
    public async Task FullCollection_DeviceHierarchyAndStorageMetadata()
    {
        var document = await ReadAsync(fixtures.CreateFullCollection());

        var group = RecordByName(document.Records, "Archive Group");
        Assert.Equal(CatalogItemKind.Folder, group.Kind);
        Assert.Null(group.ParentId);

        var catalog = RecordByName(document.Records, "PhotoDVD");
        Assert.Equal(group.Id, catalog.ParentId);

        var storage = RecordByName(document.Records, "MusicStick");
        Assert.Null(storage.ParentId);
        var props = storage.Properties;
        Assert.Equal("PHOTOS_2024", props["VolumeLabel"]);
        Assert.Equal("Brand", props["Brand"]);
        Assert.Equal("SN123", props["SerialNumber"]);
    }

    [Fact]
    public async Task MinimalSchemaVariation_ImportsWithoutOptionalColumns()
    {
        var document = await ReadAsync(fixtures.CreateMinimalCollection());

        Assert.Equal("2.8", document.Summary.AppVersion);
        var file = Assert.Single(document.Records, row => row.Kind == CatalogItemKind.File);
        Assert.Equal("readme.txt", file.Name);
        Assert.Equal(42L, file.Size);
        Assert.DoesNotContain(document.Records, row => row.Name.Contains("storage", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task MissingRequiredTable_ThrowsUnsupportedSchema()
    {
        var path = fixtures.CreateNonKatalogDatabase();
        await using var stream = File.OpenRead(path);
        var exception = await Assert.ThrowsAnyAsync<KatalogSqliteUnsupportedSchemaException>(async () =>
        {
            await KatalogSqliteReader.ReadAsync(stream, TestTemporaryFiles.Instance, path);
        });

        Assert.Contains("required table", exception.Message);
    }

    [Fact]
    public async Task OldSchemaVersion_Throws()
    {
        var path = fixtures.CreateMinimalCollection("old.db", version: "2.5");
        var failure = await Assert.ThrowsAsync<KatalogUnsupportedSchemaVersionException>(async () =>
            await plugin.ReadAsync(path, new InMemoryCatalogRepository()));
        Assert.Contains("2.5", failure.Message);
    }

    [Fact]
    public async Task EmptyCatalogs_Throws()
    {
        var path = fixtures.CreateEmptyCatalogs();
        var failure = await Assert.ThrowsAsync<KatalogSqliteEmptyCollectionException>(async () =>
            await plugin.ReadAsync(path, new InMemoryCatalogRepository()));
        Assert.Contains("no catalogs", failure.Message);
    }

    [Fact]
    public async Task GarbageBytes_Throws()
    {
        var path = Path.Combine(fixtures.DirectoryPath, "garbage.db");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]);
        var failure = await Assert.ThrowsAsync<KatalogSqliteSignatureMismatchException>(async () =>
            await plugin.ReadAsync(path, new InMemoryCatalogRepository()));
        Assert.Contains("not a Katalog", failure.Message);
    }

    [Fact]
    public async Task CancelledToken_ThrowsOperationCanceled()
    {
        var path = fixtures.CreateFullCollection("cancel.db");
        await using var stream = File.OpenRead(path);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await KatalogSqliteReader.ReadAsync(stream, TestTemporaryFiles.Instance, path, progress: null, cancellationToken: source.Token);
        });
    }

    [Fact]
    public async Task ImportUnderActiveWalWriter_SeesConsistentSnapshot()
    {
        var path = fixtures.CreateFullCollection("wal.db");
        using var writer = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=false");
        writer.Open();
        using (var command = writer.CreateCommand())
        {
            command.CommandText = "BEGIN IMMEDIATE";
            command.ExecuteNonQuery();
        }

        using (var command = writer.CreateCommand())
        {
            command.CommandText = "INSERT INTO device (device_id, device_parent_id, device_name, device_type, device_external_id, device_path) VALUES (99, 0, 'Uncommitted', 'Group', 0, '')";
            command.ExecuteNonQuery();
        }

        try
        {
            var document = await ReadAsync(path);
            Assert.Equal(3, document.Summary.TotalDevices);
        }
        finally
        {
            using var rollback = writer.CreateCommand();
            rollback.CommandText = "ROLLBACK";
            rollback.ExecuteNonQuery();
        }
    }

    [Fact]
    public async Task RepeatedImports_ProduceStableNodeIds()
    {
        var path = fixtures.CreateFullCollection("stable.db");
        var first = await ReadAsync(path);
        var second = await ReadAsync(path);

        var firstIds = first.Records.Select(row => row.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var secondIds = second.Records.Select(row => row.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
        Assert.Equal(firstIds, secondIds);
    }

    [Fact]
    public async Task SourceDatabase_IsNeverModified()
    {
        var path = fixtures.CreateFullCollection("readonly.db");
        var before = File.GetLastWriteTimeUtc(path);
        await ReadAsync(path);

        Assert.Equal(before, File.GetLastWriteTimeUtc(path));
        Assert.False(File.Exists(path + "-shm"));
    }
}
