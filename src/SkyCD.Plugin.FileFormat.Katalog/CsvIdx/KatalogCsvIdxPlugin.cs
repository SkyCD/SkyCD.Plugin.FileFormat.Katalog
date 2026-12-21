using SkyCD.Plugin.FileFormat.Katalog.CsvIdx.Exceptions;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.Plugin.FileFormat.Katalog.CsvIdx.Parsing;
using SkyCD.Plugin.FileFormat.Katalog.Import;
using SkyCD.Plugin.FileFormat.Katalog.Models;

using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Detection;
using SkyCD.SDK.FileFormats.Reading;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System;

namespace SkyCD.Plugin.FileFormat.Katalog.CsvIdx;

/// <summary>
/// File format capability plugin for importing Katalog Memory-mode CSV/IDX collection folders.
/// </summary>
public sealed class KatalogCsvIdxPlugin :
    IFileReaderCapability,
    IContentAwareFileFormatCapability,
    IFolderAwareFileFormatCapability
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "katalog-csv-idx",
            DisplayName: "Katalog Collection Folder (.csv / .idx)",
            Extensions: [".idx"],
            MimeTypes: ["application/x-katalog-index"],
            CanRead: true,
            CanWrite: false,
            SupportsFolder: true);

    /// <summary>
    /// Inspects directory contents to verify if it represents a Katalog Memory-mode collection folder.
    /// </summary>
    public bool CanHandleFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return false;
        }

        try
        {
            var hasDeviceCsv = File.Exists(Path.Combine(folderPath, "device.csv"));
            var hasStorageCsv = File.Exists(Path.Combine(folderPath, "storage.csv"));
            var hasParametersCsv = File.Exists(Path.Combine(folderPath, "parameters.csv"));
            var hasIdxFiles = Directory.EnumerateFiles(folderPath, "*.idx", SearchOption.TopDirectoryOnly)
                .Any(f => !f.EndsWith(".folders.idx", StringComparison.OrdinalIgnoreCase));

            // Must match Katalog Memory mode signatures:
            // Either device.csv + parameters.csv/storage.csv, or .idx catalog files with device.csv
            if ((hasDeviceCsv && (hasStorageCsv || hasParametersCsv)) || (hasDeviceCsv && hasIdxFiles))
            {
                return true;
            }

            // Alternatively, a folder containing .idx catalog files with Katalog headers
            if (hasIdxFiles)
            {
                var firstIdx = Directory.EnumerateFiles(folderPath, "*.idx", SearchOption.TopDirectoryOnly)
                    .FirstOrDefault(f => !f.EndsWith(".folders.idx", StringComparison.OrdinalIgnoreCase));
                if (firstIdx is not null && IsKatalogIdxFile(firstIdx))
                {
                    return true;
                }
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Inspects stream content to verify if it represents a standalone Katalog .idx catalog file.
    /// Preserves stream position.
    /// </summary>
    public bool CanHandleContent(Stream stream, string? fileName = null)
    {
        if (!stream.CanRead) return false;

        var initialPosition = stream.CanSeek ? stream.Position : -1;
        try
        {
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true,
                bufferSize: 4096, leaveOpen: true);

            var firstLine = reader.ReadLine();
            if (firstLine is not null && firstLine.StartsWith("<catalog", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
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

        var folderPath = Directory.Exists(sourcePath)
            ? sourcePath
            : File.Exists(sourcePath) ? Path.GetDirectoryName(sourcePath) : null;

        var document = !string.IsNullOrEmpty(folderPath)
            ? await ReadCollectionFolderAsync(folderPath, null, cancellationToken)
            : await ReadSingleIdxAsync(sourcePath, null, cancellationToken);

        foreach (var item in document.GetItems(metadata, cancellationToken))
        {
            yield return item;
        }
    }

    private static async Task<KatalogReportDocument> ReadCollectionFolderAsync(string folderPath,
        IProgress<int>? progress, CancellationToken cancellationToken)
    {
        progress?.Report(10);

        var paramPath = Path.Combine(folderPath, "parameters.csv");
        var parameters = await KatalogCsvIdxParser.ParseParametersAsync(paramPath, cancellationToken);

        var devicePath = Path.Combine(folderPath, "device.csv");
        var devices = await KatalogCsvIdxParser.ParseDevicesAsync(devicePath, cancellationToken);

        var storagePath = Path.Combine(folderPath, "storage.csv");
        var storages = await KatalogCsvIdxParser.ParseStorageAsync(storagePath, cancellationToken);

        var tagsPath = Path.Combine(folderPath, "tags.csv");
        var tags = await KatalogCsvIdxParser.ParseTagsAsync(tagsPath, cancellationToken);

        progress?.Report(30);

        // Find all .idx files (excluding .folders.idx)
        var allIdxFiles = Directory.EnumerateFiles(folderPath, "*.idx", SearchOption.TopDirectoryOnly)
            .Where(f => !f.EndsWith(".folders.idx", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var catalogs = new List<KatalogIdxCatalog>();
        var catalogFolders = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        var catalogStep = allIdxFiles.Count > 0 ? 50.0 / allIdxFiles.Count : 50.0;
        for (var i = 0; i < allIdxFiles.Count; i++)
        {
            var idxFile = allIdxFiles[i];
            cancellationToken.ThrowIfCancellationRequested();

            var cat = await KatalogCsvIdxParser.ParseIdxAsync(idxFile, null, cancellationToken);
            catalogs.Add(cat);

            var foldersIdxPath = Path.ChangeExtension(idxFile, null) + ".folders.idx";
            if (File.Exists(foldersIdxPath))
            {
                var folders = await KatalogCsvIdxParser.ParseFoldersIdxAsync(foldersIdxPath, cancellationToken);
                catalogFolders[cat.CatalogName] = folders;
            }

            progress?.Report(30 + (int)((i + 1) * catalogStep));
        }

        if (devices.Count == 0 && catalogs.Count == 0)
        {
            throw new KatalogEmptyCollectionException($"No Katalog devices or catalog index files found in '{folderPath}'.");
        }

        return KatalogHierarchyBuilder.Build(
            folderPath,
            parameters,
            devices,
            storages,
            tags,
            catalogs,
            catalogFolders);
    }

    private static async Task<KatalogReportDocument> ReadSingleIdxAsync(string sourcePath,
        IProgress<int>? progress, CancellationToken cancellationToken)
    {
        var catalog = await KatalogCsvIdxParser.ParseIdxAsync(sourcePath, progress, cancellationToken);
        catalog.CatalogName = Path.GetFileNameWithoutExtension(sourcePath);

        return KatalogHierarchyBuilder.Build(
            string.Empty,
            new Dictionary<string, string>(),
            [],
            [],
            [],
            [catalog],
            new Dictionary<string, List<string>>());
    }

    private static bool IsKatalogIdxFile(string filePath)
    {
        try
        {
            using var reader = new StreamReader(filePath, Encoding.UTF8);
            var line = reader.ReadLine();
            return line is not null && line.StartsWith("<catalog", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
