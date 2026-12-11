namespace SkyCD.Plugin.FileFormat.Katalog.Sqlite.Exceptions;

public sealed class KatalogRequiredTableMissingException(string required)
    : KatalogSqliteUnsupportedSchemaException($"required table '{required}' is missing. This is not a Katalog File-mode collection database.");
