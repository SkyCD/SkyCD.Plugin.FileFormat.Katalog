using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.Katalog.Import;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Plugin.FileFormat.Katalog.Sqlite.Exceptions;
using SkyCD.Plugin.FileFormat.Katalog.Sqlite.Parsing;

using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Detection;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileSystem.Temporary;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System;

namespace SkyCD.Plugin.FileFormat.Katalog.Sqlite;

/// <summary>
/// File format capability plugin for importing Katalog File-mode SQLite
/// collection databases (read-only). Catalog rows are built through the
/// shared Katalog hierarchy builder, so Memory-mode and File-mode imports
/// produce identical node shapes and stable source-to-target mappings.
/// </summary>
public sealed class KatalogSqlitePlugin(ITemporaryFileService temporaryFiles) : IFileReaderCapability, IContentAwareFileFormatCapability
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "katalog-sqlite",
            DisplayName: "Katalog SQLite Collection (*.db)",
            Extensions: [".db", ".sqlite", ".sqlite3", ".db3"],
            MimeTypes: ["application/x-sqlite3", "application/vnd.sqlite3", "application/x-katalog-sqlite"],
            CanRead: true,
            CanWrite: false);

    /// <summary>
    /// Inspects the stream content to verify if it represents a Katalog
    /// File-mode SQLite collection. Preserves the stream position.
    /// </summary>
    public bool CanHandleContent(Stream stream, string? fileName = null)
    {
        if (!stream.CanRead)
        {
            return false;
        }

        var initialPosition = stream.CanSeek ? stream.Position : -1;
        try
        {
            return KatalogSqliteRecognizer.IsKatalogSqlite(stream, fileName);
        }
        catch
        {
            return false;
        }
        finally
        {
            if (initialPosition >= 0 && stream.CanSeek)
            {
                stream.Position = initialPosition;
            }
        }
    }

    public async Task ReadAsync(string sourcePath, ICatalog catalog, CancellationToken cancellationToken = default)
    {
        var metadata = new Dictionary<string, object?>(StringComparer.Ordinal);
        await catalog.Items.ReplaceAsync(ReadRecordsAsync(sourcePath, metadata, cancellationToken), cancellationToken);
        foreach (var (name, value) in metadata)
        {
            catalog.Properties[name] = value;
        }
    }

    private async IAsyncEnumerable<CatalogItem> ReadRecordsAsync(string sourcePath,
        Dictionary<string, object?> metadata, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
            bufferSize: 4096, useAsync: true);
        if (!CanHandleContent(source, Path.GetFileName(sourcePath)))
        {
            throw new KatalogSqliteSignatureMismatchException();
        }

        var snapshot = await KatalogSqliteReader.ReadAsync(source, temporaryFiles, sourcePath, null,
            cancellationToken);
        var document = KatalogHierarchyBuilder.Build(
            Path.GetDirectoryName(sourcePath) ?? string.Empty,
            snapshot.Parameters,
            snapshot.Devices,
            snapshot.Storages,
            snapshot.Tags,
            snapshot.Catalogs,
            snapshot.CatalogFolders);

        var diagnostics = snapshot.Diagnostics.Concat(document.Summary.Diagnostics).ToList();
        var report = document with { Summary = document.Summary with { Diagnostics = diagnostics } };

        foreach (var item in report.GetItems(metadata, cancellationToken))
        {
            yield return item;
        }
    }
}
