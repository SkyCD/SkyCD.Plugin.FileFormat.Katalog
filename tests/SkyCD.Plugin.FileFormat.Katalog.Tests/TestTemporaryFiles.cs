using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.FileSystem.Temporary;

internal sealed class TestTemporaryFiles : ITemporaryFileService
{
    internal static TestTemporaryFiles Instance { get; } = new();

    public ITemporaryFileLease Create(string fileName) =>
        new FileLease(Directory.CreateTempSubdirectory(), fileName);

    public ITemporaryDirectoryLease CreateDirectory(string? parentDirectory = null) =>
        throw new NotSupportedException();

    public async Task<ITemporaryFileLease> CopyFromAsync(
        Stream source, string fileName, CancellationToken cancellationToken = default)
    {
        var lease = Create(fileName);
        try
        {
            await using var target = File.Create(lease.Path);
            await source.CopyToAsync(target, cancellationToken);
            return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    private sealed class FileLease(DirectoryInfo directory, string fileName) : ITemporaryFileLease
    {
        public string Path => System.IO.Path.Combine(directory.FullName, fileName);

        public void Dispose() => directory.Delete(recursive: true);
    }
}
