using BreakSystem.Web.Models;

namespace BreakSystem.Web.Authorization;

/// <summary>Reglas centralizadas de acceso a expedientes por rol.</summary>
public static class ExpedienteAccess
{
    public static bool CanView(Expediente expediente, int userId, bool isAdmin, bool isCliente)
    {
        if (isAdmin) return true;
        if (isCliente) return expediente.IdUsuarioCliente == userId;
        return expediente.IdUsuarioCreador == userId;
    }

    public static bool CanManage(Expediente expediente, int userId, bool isAdmin, bool isCliente)
    {
        if (isCliente) return false;
        if (isAdmin) return true;
        return expediente.IdUsuarioCreador == userId;
    }
}
