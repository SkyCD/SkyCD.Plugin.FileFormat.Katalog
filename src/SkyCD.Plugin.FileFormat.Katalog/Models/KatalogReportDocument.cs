using System.Collections.Generic;
using SkyCD.SDK.Database.Catalog.Items;
using System.Text.Json;
using System.Threading;


namespace SkyCD.Plugin.FileFormat.Katalog.Models;

/// <summary>Reconstructed catalog records and the collection import report.</summary>
internal sealed record KatalogReportDocument(IReadOnlyList<CatalogItem> Records, KatalogImportSummary Summary)
{
    public IEnumerable<CatalogItem> GetItems(Dictionary<string, object?> metadata, CancellationToken cancellationToken)
    {
        foreach (var record in Records)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return record;
        }

        cancellationToken.ThrowIfCancellationRequested();
        metadata["katalogImportSummary"] = JsonSerializer.SerializeToElement(Summary, JsonSerializerOptions.Web);
    }
}
