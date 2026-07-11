using BreakSystem.Web.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace BreakSystem.Web.Services;

public interface INotificationRealtimePublisher
{
    Task NotifyUserAsync(int userId, CancellationToken ct = default);

    Task NotifyUsersAsync(IEnumerable<int> userIds, CancellationToken ct = default);

    Task NotifyAdminsAsync(CancellationToken ct = default);
}

public class NotificationRealtimePublisher : INotificationRealtimePublisher
{
    private readonly IHubContext<NotificationsHub> _hub;

    public NotificationRealtimePublisher(IHubContext<NotificationsHub> hub) => _hub = hub;

    public Task NotifyUserAsync(int userId, CancellationToken ct = default) =>
        NotifyUsersAsync([userId], ct);

    public Task NotifyUsersAsync(IEnumerable<int> userIds, CancellationToken ct = default)
    {
        var groups = userIds
            .Where(id => id > 0)
            .Distinct()
            .Select(NotificationsHub.UserGroup)
            .ToList();

        if (groups.Count == 0)
        {
            return Task.CompletedTask;
        }

        return _hub.Clients.Groups(groups).SendAsync(NotificationsHub.UpdatedEvent, ct);
    }

    public Task NotifyAdminsAsync(CancellationToken ct = default) =>
        _hub.Clients.Group(NotificationsHub.AdminsGroup)
            .SendAsync(NotificationsHub.UpdatedEvent, ct);
}
