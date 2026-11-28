# Katalog plugin for SkyCD

Import Katalog Memory-mode CSV/IDX collections and File-mode SQLite collections.

[Visit the Katalog project](https://github.com/StephaneCouturier/Katalog).

## Install and use

Open the plugin marketplace in SkyCD 3 Options, search for **Katalog**, and install the plugin. Select the catalog or report you want to import in SkyCD. Use the original application to export a report if your catalog version needs one.

## Run the tests

With the .NET 10 SDK and read access to the SkyCD GitHub Packages NuGet source, run:

    dotnet test tests/SkyCD.Plugin.FileFormat.Katalog.Tests/SkyCD.Plugin.FileFormat.Katalog.Tests.csproj -c Release

## License

[MIT](LICENSE). The [original SkyCD notice](NOTICE-SkyCD-BSD-2-Clause.txt) applies to code extracted from SkyCD. Bundled dependencies retain their own licenses.
