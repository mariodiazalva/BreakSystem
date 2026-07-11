using BreakSystem.Web.Models;
using BreakSystem.Web.Repositories;
using BreakSystem.Web.Services.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Services.Expedientes;

public class ExpedienteCommandService : IExpedienteCommandService
{
    private readonly IUnitOfWork _uow;
    private readonly IExpedienteCatalogService _catalog;
    private readonly ITenantContext _tenant;

    public ExpedienteCommandService(
        IUnitOfWork uow,
        IExpedienteCatalogService catalog,
        ITenantContext tenant)
    {
        _uow = uow;
        _catalog = catalog;
        _tenant = tenant;
    }

    public async Task<ExpedienteCommandResult> CreateAsync(CrearExpedienteCommand command, CancellationToken ct = default)
    {
        if (!await _catalog.IsEstadoValidoAsync(command.IdEstado, ct))
        {
            return ExpedienteCommandResult.Fail(ExpedienteCommandError.InvalidEstado);
        }

        if (!await _catalog.IsTipoValidoAsync(command.IdTipoExpediente, ct))
        {
            return ExpedienteCommandResult.Fail(ExpedienteCommandError.InvalidTipo);
        }

        var codigo = await GenerateCodigoAsync(ct);
        var expediente = new Expediente
        {
            CodigoExpediente = codigo,
            Descripcion = string.IsNullOrWhiteSpace(command.Descripcion) ? null : command.Descripcion.Trim(),
            FechaRegistro = DateTime.Now,
            IdUsuarioCreador = command.UserId,
            IdEstado = command.IdEstado,
            IdTipoExpediente = command.IdTipoExpediente,
            IdTenant = _tenant.TenantId ?? 1,
            Activo = true,
        };

        await _uow.Repository<Expediente>().AddAsync(expediente, ct);
        await _uow.SaveChangesAsync(ct);

        return ExpedienteCommandResult.Ok(expediente);
    }

    public async Task<ExpedienteCommandResult> UpdateAsync(ActualizarExpedienteCommand command, CancellationToken ct = default)
    {
        var repo = _uow.Repository<Expediente>();
        var expediente = await repo.FirstOrDefaultAsync(e => e.IdExpediente == command.IdExpediente, ct);
        if (expediente == null)
        {
            return ExpedienteCommandResult.Fail(ExpedienteCommandError.NotFound);
        }

        if (!command.IsAdmin && expediente.IdUsuarioCreador != command.UserId)
        {
            return ExpedienteCommandResult.Fail(ExpedienteCommandError.Forbidden);
        }

        if (_tenant.IsMultiTenantEnabled
            && _tenant.TenantId is int tenantId
            && expediente.IdTenant != tenantId)
        {
            return ExpedienteCommandResult.Fail(ExpedienteCommandError.Forbidden);
        }

        if (!await _catalog.IsEstadoValidoAsync(command.IdEstado, ct))
        {
            return ExpedienteCommandResult.Fail(ExpedienteCommandError.InvalidEstado);
        }

        if (!await _catalog.IsTipoValidoAsync(command.IdTipoExpediente, ct))
        {
            return ExpedienteCommandResult.Fail(ExpedienteCommandError.InvalidTipo);
        }

        expediente.IdTipoExpediente = command.IdTipoExpediente;
        expediente.IdEstado = command.IdEstado;
        expediente.Descripcion = string.IsNullOrWhiteSpace(command.Descripcion) ? null : command.Descripcion.Trim();

        if (command.IsAdmin)
        {
            expediente.IdUsuarioCliente = command.IdUsuarioCliente is > 0
                ? command.IdUsuarioCliente
                : null;
        }

        repo.Update(expediente);
        await _uow.SaveChangesAsync(ct);

        return ExpedienteCommandResult.Ok(expediente);
    }

    public async Task<string> GenerateCodigoAsync(CancellationToken ct = default)
    {
        var year = DateTime.Now.Year;
        var prefix = $"EXP-{year}-";
        var repo = _uow.Repository<Expediente>();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var sufijos = await repo.Query()
                .Where(e => e.CodigoExpediente.StartsWith(prefix))
                .Select(e => e.CodigoExpediente.Substring(prefix.Length))
                .ToListAsync(ct);

            var nextSeq = 1;
            foreach (var s in sufijos)
            {
                if (int.TryParse(s, out var n) && n + 1 > nextSeq)
                {
                    nextSeq = n + 1;
                }
            }

            var codigo = $"{prefix}{nextSeq:000}";
            if (!await repo.AnyAsync(e => e.CodigoExpediente == codigo, ct))
            {
                return codigo;
            }
        }

        return $"{prefix}{Guid.NewGuid().ToString("N")[..6]}";
    }
}
