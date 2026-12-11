using System;

namespace SkyCD.Plugin.FileFormat.Katalog.Sqlite.Exceptions;

public sealed class KatalogUnsupportedSchemaVersionException(string schemaVersion, Version minimum)
    : KatalogSqliteUnsupportedSchemaException($"schema version '{schemaVersion}' predates the supported File-mode layout (minimum {minimum}).");
