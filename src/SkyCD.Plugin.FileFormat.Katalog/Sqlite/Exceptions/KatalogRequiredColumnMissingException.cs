namespace SkyCD.Plugin.FileFormat.Katalog.Sqlite.Exceptions;

public sealed class KatalogRequiredColumnMissingException(string table, string column)
    : KatalogSqliteUnsupportedSchemaException($"table '{table}' lacks required column '{column}'.");
