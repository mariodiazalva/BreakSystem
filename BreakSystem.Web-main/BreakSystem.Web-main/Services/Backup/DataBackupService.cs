using BreakSystem.Web.Data;
using Microsoft.EntityFrameworkCore;
using System.IO.Compression;
using System.Text.Json;

namespace BreakSystem.Web.Services.Backup;

public sealed class DataBackupService : IDataBackupService
{
    private readonly ApplicationDbContext _db;

    public DataBackupService(ApplicationDbContext db) => _db = db;

    public async Task<(byte[] Content, string FileName)> ExportJsonArchiveAsync(CancellationToken ct = default)
    {
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        var fileName = $"breaksystem-backup-{stamp}.zip";

        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            await AddJsonEntryAsync(zip, "tenants.json",
                await _db.Tenants.AsNoTracking()
                    .Select(t => new { t.IdTenant, t.Codigo, t.Nombre, t.Activo })
                    .ToListAsync(ct), ct);

            await AddJsonEntryAsync(zip, "roles.json",
                await _db.Roles.AsNoTracking()
                    .Select(r => new { r.IdRol, r.NombreRol, r.Activo })
                    .ToListAsync(ct), ct);

            await AddJsonEntryAsync(zip, "usuarios.json",
                await _db.Usuarios.AsNoTracking()
                    .Select(u => new { u.IdUsuario, u.Nombre, u.Correo, u.IdRol, u.IdTenant, u.Activo, u.FechaCreacion })
                    .ToListAsync(ct), ct);

            await AddJsonEntryAsync(zip, "expedientes.json",
                await _db.Expedientes.AsNoTracking()
                    .Select(e => new
                    {
                        e.IdExpediente,
                        e.CodigoExpediente,
                        e.Descripcion,
                        e.IdEstado,
                        e.IdTipoExpediente,
                        e.IdUsuarioCreador,
                        e.IdUsuarioCliente,
                        e.IdTenant,
                        e.FechaRegistro,
                        e.Activo,
                    })
                    .ToListAsync(ct), ct);

            await AddJsonEntryAsync(zip, "catalogos.json", new
            {
                Estados = await _db.EstadosExpedientes.AsNoTracking().ToListAsync(ct),
                TiposDocumento = await _db.TiposDocumentos.AsNoTracking().ToListAsync(ct),
                TiposPago = await _db.TiposPagos.AsNoTracking().ToListAsync(ct),
                TiposExpediente = await _db.TiposExpediente.AsNoTracking().ToListAsync(ct),
            }, ct);

            await AddJsonEntryAsync(zip, "meta.json", new
            {
                ExportedUtc = DateTime.UtcNow,
                Application = "BreakSystem.Web",
                Version = "1.0",
            }, ct);
        }

        return (memory.ToArray(), fileName);
    }

    private static async Task AddJsonEntryAsync<T>(ZipArchive zip, string entryName, T data, CancellationToken ct)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
        await using var stream = entry.Open();
        await JsonSerializer.SerializeAsync(stream, data, new JsonSerializerOptions { WriteIndented = true }, ct);
    }
}
