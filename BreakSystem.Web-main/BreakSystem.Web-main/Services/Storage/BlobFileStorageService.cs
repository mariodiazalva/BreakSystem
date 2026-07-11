using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;

namespace BreakSystem.Web.Services.Storage;

/// <summary>
/// Almacenamiento en Azure Blob Storage. Las rutas relativas se guardan con el mismo
/// prefijo <c>App_Data/...</c> usado por el modo local para compatibilidad con la BD.
/// </summary>
public sealed class BlobFileStorageService : IFileStorageService
{
    private readonly StorageOptions _options;
    private readonly BlobContainerClient _container;

    public BlobFileStorageService(IOptions<StorageOptions> options)
    {
        _options = options.Value;

        if (string.IsNullOrWhiteSpace(_options.BlobConnectionString))
        {
            throw new InvalidOperationException(
                "Storage:Mode=Blob requiere Storage:BlobConnectionString configurado.");
        }

        var service = new BlobServiceClient(_options.BlobConnectionString);
        _container = service.GetBlobContainerClient(_options.ContainerName);
        _container.CreateIfNotExists(PublicAccessType.None);
    }

    public async Task<(string RelativePath, string OriginalName)> SaveAsync(
        Stream content,
        string originalFileName,
        string subFolder,
        CancellationToken ct = default)
    {
        var originalName = Path.GetFileName(originalFileName);
        var ext = Path.GetExtension(originalName);
        var storageFileName = $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}{ext}";

        var relativePath = Path.Combine(_options.LocalRoot, subFolder, storageFileName)
            .Replace('\\', '/');

        var blob = _container.GetBlobClient(ToBlobName(relativePath));
        await blob.UploadAsync(content, overwrite: true, cancellationToken: ct);

        return (relativePath, originalName);
    }

    public string GetFullPath(string relativePath)
    {
        // Descarga síncrona a archivo temporal para compatibilidad con código legacy.
        var temp = Path.Combine(Path.GetTempPath(), "BreakSystem", Guid.NewGuid().ToString("N") + Path.GetExtension(relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(temp)!);

        var blob = _container.GetBlobClient(ToBlobName(relativePath));
        if (!blob.Exists())
        {
            return temp;
        }

        using var fs = File.Create(temp);
        blob.DownloadTo(fs);
        return temp;
    }

    public async Task<Stream?> OpenReadAsync(string relativePath, CancellationToken ct = default)
    {
        var blob = _container.GetBlobClient(ToBlobName(relativePath));
        if (!await blob.ExistsAsync(ct))
        {
            return null;
        }

        var response = await blob.DownloadStreamingAsync(cancellationToken: ct);
        return response.Value.Content;
    }

    public bool TryDelete(string relativePath)
    {
        try
        {
            return _container.DeleteBlobIfExists(ToBlobName(relativePath));
        }
        catch
        {
            return false;
        }
    }

    private static string ToBlobName(string relativePath) =>
        relativePath.Replace('\\', '/').TrimStart('/');
}
