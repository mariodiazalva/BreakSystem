using BreakSystem.Web.Models;

namespace BreakSystem.Web.Services;

public interface ICalendarService
{
    Task<IReadOnlyList<CalendarioEventoDto>> GetEventosAsync(
        int userId,
        bool esAdmin,
        int anio,
        int mes,
        CancellationToken ct = default);

    Task<int> CrearEventoAsync(int userId, CrearEventoCalendarioViewModel model, CancellationToken ct = default);

    Task<bool> EliminarEventoAsync(int userId, int idEvento, bool esAdmin, CancellationToken ct = default);

    Task<EventoCalendario?> GetEventoAsync(int userId, int idEvento, bool esAdmin, CancellationToken ct = default);

    Task<bool> ActualizarEventoAsync(int userId, EditarEventoCalendarioViewModel model, bool esAdmin, CancellationToken ct = default);
}
