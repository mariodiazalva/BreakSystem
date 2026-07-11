using BreakSystem.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BreakSystem.Web.Hubs;

[Authorize]
public class NotificationsHub : Hub
{
    public const string UpdatedEvent = "notificationsUpdated";
    public const string AdminsGroup = "admins";

    public static string UserGroup(int userId) => $"user-{userId}";

    public override async Task OnConnectedAsync()
    {
        var user = Context.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            await base.OnConnectedAsync();
            return;
        }

        var userId = CurrentUser.GetIdOrNull(user);
        if (userId.HasValue)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId.Value));
        }

        if (user.IsInRole(RoleNames.Administrador))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminsGroup);
        }

        await base.OnConnectedAsync();
    }
}
