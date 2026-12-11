namespace SkyCD.Plugin.FileFormat.Katalog.Sqlite.Exceptions;

public sealed class KatalogSqliteSignatureMismatchException()
    : KatalogSqliteUnsupportedSchemaException("not a Katalog File-mode SQLite collection database");
