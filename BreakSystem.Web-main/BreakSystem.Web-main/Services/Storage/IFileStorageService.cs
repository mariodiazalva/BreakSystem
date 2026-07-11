namespace BreakSystem.Web.Services.Storage;

public sealed class StorageOptions
{
    /// <summary><c>Local</c> (disco) o <c>Blob</c> (Azure Blob Storage).</summary>
    public string Mode { get; set; } = "Local";

    public string LocalRoot { get; set; } = "App_Data";

    public string? BlobConnectionString { get; set; }

    public string ContainerName { get; set; } = "breaksystem";
}

public interface IFileStorageService
{
    Task<(string RelativePath, string OriginalName)> SaveAsync(
        Stream content,
        string originalFileName,
        string subFolder,
        CancellationToken ct = default);

    string GetFullPath(string relativePath);

    Task<Stream?> OpenReadAsync(string relativePath, CancellationToken ct = default);

    bool TryDelete(string relativePath);
}
