using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Documents;

public class DocumentVersionService : IDocumentVersionService
{
    private readonly IUnitOfWork _uow;

    public DocumentVersionService(IUnitOfWork uow)
    {
        _uow = uow;
    }

    public async Task<int> RecordVersionAsync(DocumentVersionRecordRequest request, CancellationToken ct = default)
    {
        var repo = _uow.Repository<DocumentoVersion>();
        var latest = await repo.Query()
            .Where(v => v.IdExpediente == request.IdExpediente && v.IdTipoDocumento == request.IdTipoDocumento)
            .MaxAsync(v => (int?)v.Version, ct) ?? 0;

        var version = latest + 1;
        await repo.AddAsync(new DocumentoVersion
        {
            IdExpediente = request.IdExpediente,
            IdTipoDocumento = request.IdTipoDocumento,
            Version = version,
            NombreArchivo = request.NombreArchivo,
            RutaArchivo = request.RutaArchivo,
            CreadoUtc = DateTime.UtcNow,
            IdUsuario = request.IdUsuario,
            IdDocumentoPendiente = request.IdDocumentoPendiente,
            IdDocumento = request.IdDocumento,
        }, ct);

        await _uow.SaveChangesAsync(ct);
        return version;
    }

    public async Task<IReadOnlyList<DocumentVersionSummary>> GetHistoryAsync(
        int idExpediente,
        int idTipoDocumento,
        CancellationToken ct = default)
    {
        return await _uow.Repository<DocumentoVersion>()
            .Query()
            .Where(v => v.IdExpediente == idExpediente && v.IdTipoDocumento == idTipoDocumento)
            .OrderByDescending(v => v.Version)
            .Select(v => new DocumentVersionSummary
            {
                Version = v.Version,
                NombreArchivo = v.NombreArchivo,
                CreadoUtc = v.CreadoUtc,
                IdUsuario = v.IdUsuario,
                IdDocumentoPendiente = v.IdDocumentoPendiente,
            })
            .ToListAsync(ct);
    }
}
