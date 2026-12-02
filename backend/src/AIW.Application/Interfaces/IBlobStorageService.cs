namespace AIW.Application.Interfaces;

public interface IBlobStorageService
{
    Task<string> UploadAsync(Guid workspaceId, string fileName, Stream content, CancellationToken ct = default);
    Task<Stream> DownloadAsync(string storagePath, CancellationToken ct = default);
    Task<string> ReadAsTextAsync(string storagePath, CancellationToken ct = default);
    Task DeleteAsync(string storagePath, CancellationToken ct = default);
}