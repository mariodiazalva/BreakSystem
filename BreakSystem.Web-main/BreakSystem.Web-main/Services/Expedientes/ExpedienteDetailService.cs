using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using BreakSystem.Web.Services.Tenancy;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Expedientes;

public class ExpedienteDetailService : IExpedienteDetailService
{
    private readonly IUnitOfWork _uow;
    private readonly ITenantContext _tenant;

    public ExpedienteDetailService(IUnitOfWork uow, ITenantContext tenant)
    {
        _uow = uow;
        _tenant = tenant;
    }

    public async Task<ExpedienteDetailResult> GetDetailAsync(ExpedienteDetailRequest request, CancellationToken ct = default)
    {
        var expediente = await _uow.Repository<Expediente>()
            .Query()
            .Include(e => e.TipoExpediente)
            .Include(e => e.IdEstadoNavigation)
            .Include(e => e.IdUsuarioCreadorNavigation)
            .FirstOrDefaultAsync(e => e.IdExpediente == request.IdExpediente, ct);

        if (expediente == null)
        {
            return ExpedienteDetailResult.Fail(ExpedienteDetailError.NotFound);
        }

        if (_tenant.IsMultiTenantEnabled
            && _tenant.TenantId is int tenantId
            && expediente.IdTenant != tenantId)
        {
            return ExpedienteDetailResult.Fail(ExpedienteDetailError.Forbidden);
        }

        if (!request.IsAdmin)
        {
            if (request.IsCliente)
            {
                if (expediente.IdUsuarioCliente != request.UserId)
                {
                    return ExpedienteDetailResult.Fail(ExpedienteDetailError.Forbidden);
                }
            }
            else if (expediente.IdUsuarioCreador != request.UserId)
            {
                return ExpedienteDetailResult.Fail(ExpedienteDetailError.Forbidden);
            }
        }

        var canManage = !request.IsCliente
            && (request.IsAdmin || expediente.IdUsuarioCreador == request.UserId);
        var id = request.IdExpediente;

        var historialRows = await _uow.Repository<Historiale>()
            .Query()
            .Include(h => h.IdUsuarioNavigation)
            .Where(h => h.IdExpediente == id)
            .OrderByDescending(h => h.Fecha)
            .Take(100)
            .Select(h => new HistorialTimelineItemDto
            {
                Fecha = h.Fecha,
                Accion = h.Accion,
                UsuarioNombre = h.IdUsuarioNavigation.Nombre,
                UsuarioCorreo = h.IdUsuarioNavigation.Correo,
            })
            .ToListAsync(ct);

        var docsRows = await _uow.Repository<DocumentoPendienteAprobacion>()
            .Query()
            .Include(d => d.TipoDocumento)
            .Include(d => d.UsuarioEnvia)
            .Where(d => d.IdExpediente == id)
            .OrderByDescending(d => d.FechaSubida)
            .Take(50)
            .Select(d => new DocumentoDelExpedienteDto
            {
                IdDocumentoPendiente = d.IdDocumentoPendiente,
                NombreArchivo = d.NombreArchivo,
                Estado = d.Estado,
                FechaSubida = d.FechaSubida,
                TipoDocumentoNombre = d.TipoDocumento != null ? d.TipoDocumento.Nombre : null,
                EnviadoPorCorreo = d.UsuarioEnvia != null ? d.UsuarioEnvia.Correo : null,
                IdUsuarioEnvia = d.IdUsuarioEnvia,
                IdTipoDocumento = d.IdTipoDocumento,
            })
            .ToListAsync(ct);

        await ApplyVersionNumbersAsync(docsRows, id, ct);

        var conyuges = await _uow.Repository<Conyuge>()
            .Query()
            .Where(c => c.IdExpediente == id && c.Activo)
            .OrderBy(c => c.Nombres)
            .ToListAsync(ct);

        var pagos = await _uow.Repository<Pago>()
            .Query()
            .Include(p => p.IdTipoPagoNavigation)
            .Where(p => p.IdExpediente == id && p.Activo)
            .OrderByDescending(p => p.FechaPago)
            .ToListAsync(ct);

        var tiposPago = await _uow.Repository<TiposPago>()
            .Query()
            .OrderBy(t => t.Nombre)
            .Select(t => new SelectListItem { Value = t.IdTipoPago.ToString(), Text = t.Nombre })
            .ToListAsync(ct);

        var vm = new ExpedienteDetalleViewModel
        {
            Expediente = expediente,
            CreadorNombre = expediente.IdUsuarioCreadorNavigation?.Nombre ?? "—",
            CreadorCorreo = expediente.IdUsuarioCreadorNavigation?.Correo ?? "—",
            Historial = historialRows,
            DocumentosEnTramite = docsRows,
            Conyuges = conyuges,
            Pagos = pagos,
            CanGestionar = canManage,
            FormConyuge = new AgregarConyugeViewModel { IdExpediente = id },
            FormPago = new RegistrarPagoViewModel { IdExpediente = id },
        };

        return ExpedienteDetailResult.Ok(vm, tiposPago);
    }

    private async Task ApplyVersionNumbersAsync(List<DocumentoDelExpedienteDto> docs, int idExpediente, CancellationToken ct)
    {
        if (docs.Count == 0) return;

        var pendingIds = docs.Select(d => d.IdDocumentoPendiente).ToList();
        var versions = await _uow.Repository<DocumentoVersion>()
            .Query()
            .Where(v => v.IdExpediente == idExpediente
                && v.IdDocumentoPendiente != null
                && pendingIds.Contains(v.IdDocumentoPendiente.Value))
            .Select(v => new { v.IdDocumentoPendiente, v.Version })
            .ToListAsync(ct);

        var map = versions.ToDictionary(v => v.IdDocumentoPendiente!.Value, v => v.Version);
        foreach (var doc in docs)
        {
            if (map.TryGetValue(doc.IdDocumentoPendiente, out var ver))
            {
                doc.Version = ver;
            }
        }
    }
}
