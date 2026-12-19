[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.Katalog?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.Katalog?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Katalog/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.Katalog/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Katalog/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.Katalog/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Katalog/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Katalog Fileformats (readonly)

This plugin lets SkyCD open the catalogs made by [Katalog](https://stephanecouturier.github.io/Katalog/),
a free cataloging program that runs on [Windows](https://www.microsoft.com/en-us/windows), Linux and
[macOS](https://www.apple.com/macos/). Katalog keeps a list of the files on your discs, drives and
memory sticks, so you can find a file without plugging anything in. With the plugin installed, a
Katalog catalog opens in SkyCD as an ordinary catalog: browse the drives and folders it recorded,
search for entries, and see the details Katalog kept, such as sizes, dates, checksums, tags and
image, video and audio details. Opening is read-only: SkyCD never changes the original file and
cannot save a catalog back in this format.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Katalog Fileformats (readonly)" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.Katalog.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Katalog/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the files from `lib/net10.0/` (the plugin
   assembly, its `.deps.json`, and the database libraries it needs, including the `runtimes`
   subfolder) into a new folder under your SkyCD plugin folder (set under **Options → Plugins →
   Plugin folder**). The package carries no copy of the SkyCD SDK assembly, because SkyCD provides
   that one itself.
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

The same package is published to the SkyCD GitHub Packages feed, and the marketplace feed lists
every released version, so the marketplace route is the simplest one.

## Opening a catalog

Choose **File → Open…** (`Ctrl+O`) and pick the catalog. The plugin adds two file types to the
dialog: **Katalog SQLite Collection** for `.db`, `.sqlite`, `.sqlite3` and `.db3` files, and
**Katalog Collection Folder (.csv / .idx)** for `.idx` files. Picking one `.idx` file imports the
whole collection folder it sits in, so you get every catalog stored there. The stored details show
on Properties (`Alt+Enter`). The plugin adds no settings page and no window of its own.

## What this plugin supports

Imported from each Katalog catalog, from a single database file or from a collection folder:

- **Groups**: a recorded group becomes a folder, and groups nest, so the tree you built in Katalog
  appears the same way in SkyCD. A group that names a parent group which is not in the catalog is
  placed at the top level instead of failing the import.
- **Drives and discs**: each recorded device becomes an entry named after it, for example
  `Backup Disk 1`, with the total size Katalog recorded. A device that is not a disc itself, for
  example a storage entry, becomes a folder. A disc stored inside a group appears under that group.
- **Folders and files**: the folder tree of each catalog and the files inside it, with the recorded
  names and sizes.
- **Device details** on Properties: `Comment`, `Path`, and, when the catalog also describes the
  physical media behind the device, `VolumeLabel`, `Brand`, `Model`, `SerialNumber`, `FileSystem`
  and `StorageComment`.
- **File details** on Properties: `Modified` when the catalog recorded a date, `SHA256` when Katalog
  calculated a checksum, `MimeType`, `FileType`, and `Tags` as a comma separated list when the file
  carries a tag. Media files also carry `Dimensions` in the form `800x600`, `VideoDuration`,
  `AudioDuration`, `Artist`, `Album` and `Title`.
- **Index files with fewer columns**: an index file whose rows carry only the path, size and date
  imports as is, and the optional details are left out.

## Not supported

- **Saving back**: SkyCD cannot write or export this format. Opening a catalog never writes to your
  Katalog files: a database file is copied to a temporary location and read read-only, and the index
  files in a collection folder are only read.
- **Older databases**: a database file whose schema version is older than 2.6 is rejected with an
  error, because the import needs the layout that version introduced.
- **Files that are not catalogs**: a database file without the tables the import needs, or a
  database that holds no catalogs at all, produces an error message instead of a half imported
  catalog. A file that looks like a database but is unreadable reports that it is corrupt.
- **Damaged rows**: a device, storage or tag row with too few fields is skipped, and a file entry
  with an empty path is ignored, so the rest of the catalog still imports.
- **Paths that leave the catalog**: an entry whose recorded path points outside the collection
  folder, for example `../../etc/passwd`, fails the import rather than being placed anywhere.
- **Katalog features with no place in a catalog entry**: thumbnails and preview images, search
  presets, backup and replication links, statistics, and Katalog's own filter settings are not
  imported.
- **Some stored media details**: image orientation, video resolution and codec, audio genre, year,
  track number, bitrate and sample rate, and any extra metadata text stay in the catalog file and
  do not appear on the entry.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [SQLitePCLRaw.lib.e_sqlite3](third-party-licenses/SQLitePCLRaw.lib.e_sqlite3) (Apache-2.0)

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Katalog/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK, at the version pinned in `global.json`. The plugin and
  its tests build from the published `SkyCD.SDK` and `SkyCD.Testing` packages, so no SkyCD checkout
  is needed. Restore needs access to the SkyCD GitHub Packages feed configured in `NuGet.Config`.
- Build and test. The repository has no solution file, so build the projects directly:

      dotnet build src/SkyCD.Plugin.FileFormat.Katalog/SkyCD.Plugin.FileFormat.Katalog.csproj -c Release
      dotnet test tests/SkyCD.Plugin.FileFormat.Katalog.Tests/SkyCD.Plugin.FileFormat.Katalog.Tests.csproj -c Release

  The tests use the fixture files bundled with the repository and databases they build themselves,
  so running them needs no Katalog installation.

Katalog itself is a
separate project; its [source code is on GitHub](https://github.com/StephaneCouturier/Katalog).