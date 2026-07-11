namespace BreakSystem.Web.Services.Backup;

public interface IDataBackupService
{
    Task<(byte[] Content, string FileName)> ExportJsonArchiveAsync(CancellationToken ct = default);
}
