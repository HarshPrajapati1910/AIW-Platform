using AIW.Application.Interfaces;
using Microsoft.Extensions.Configuration;

namespace AIW.Infrastructure.Storage;

public sealed class LocalDiskBlobStorageService(IConfiguration configuration) : IBlobStorageService
{
    private readonly string _rootPath = Path.GetFullPath(
        configuration["Storage:LocalRootPath"] ?? Path.Combine(Directory.GetCurrentDirectory(), "storage"));

    public async Task<string> UploadAsync(Guid workspaceId, string fileName, Stream content, CancellationToken ct = default)
    {
        var safeFileName = $"{Guid.NewGuid():N}_{Path.GetFileName(fileName)}";
        var relativePath = Path.Combine("tenants", workspaceId.ToString("N"), "docs", safeFileName);
        var fullPath = ResolveSafePath(relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var fileStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(fileStream, ct);

        return relativePath.Replace('\\', '/');
    }

    public Task<Stream> DownloadAsync(string storagePath, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storagePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Stored document was not found.", storagePath);

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult(stream);
    }

    public async Task<string> ReadAsTextAsync(string storagePath, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storagePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Stored document was not found.", storagePath);

        return await File.ReadAllTextAsync(fullPath, ct);
    }

    public Task DeleteAsync(string storagePath, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storagePath);
        if (File.Exists(fullPath))
            File.Delete(fullPath);

        return Task.CompletedTask;
    }

    private string ResolveSafePath(string relativePath)
    {
        var combined = Path.GetFullPath(Path.Combine(_rootPath, relativePath));
        if (!combined.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Invalid storage path traversal attempt.");

        return combined;
    }
}