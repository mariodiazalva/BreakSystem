using Microsoft.Extensions.Options;

namespace BreakSystem.Web.Services.Storage;

public sealed class LocalFileStorageService : IFileStorageService
{
    private readonly IWebHostEnvironment _env;
    private readonly StorageOptions _options;

    public LocalFileStorageService(IWebHostEnvironment env, IOptions<StorageOptions> options)
    {
        _env = env;
        _options = options.Value;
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

        var fullPath = GetFullPath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var fs = File.Create(fullPath);
        await content.CopyToAsync(fs, ct);

        return (relativePath, originalName);
    }

    public string GetFullPath(string relativePath)
    {
        var normalized = relativePath.Replace('/', Path.DirectorySeparatorChar);
        return Path.Combine(_env.ContentRootPath, normalized);
    }

    public Task<Stream?> OpenReadAsync(string relativePath, CancellationToken ct = default)
    {
        var fullPath = GetFullPath(relativePath);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = File.OpenRead(fullPath);
        return Task.FromResult<Stream?>(stream);
    }

    public bool TryDelete(string relativePath)
    {
        try
        {
            var full = GetFullPath(relativePath);
            if (File.Exists(full))
            {
                File.Delete(full);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}
