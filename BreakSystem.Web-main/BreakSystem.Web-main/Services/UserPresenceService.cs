using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace BreakSystem.Web.Services;

public class UserPresenceService
{
    private static readonly TimeSpan OnlineWindow = TimeSpan.FromMinutes(15);
    private readonly ConcurrentDictionary<int, DateTime> _lastSeenUtc = new();

    public void MarkSeen(int userId)
    {
        _lastSeenUtc[userId] = DateTime.UtcNow;
    }

    public void MarkOffline(int userId)
    {
        _lastSeenUtc.TryRemove(userId, out _);
    }

    public bool IsOnline(int userId)
    {
        return GetLastSeenUtc(userId) is DateTime lastSeenUtc
            && DateTime.UtcNow - lastSeenUtc <= OnlineWindow;
    }

    public DateTime? GetLastSeenUtc(int userId)
    {
        if (!_lastSeenUtc.TryGetValue(userId, out var lastSeenUtc))
        {
            return null;
        }

        if (DateTime.UtcNow - lastSeenUtc > OnlineWindow)
        {
            _lastSeenUtc.TryRemove(userId, out _);
            return null;
        }

        return lastSeenUtc;
    }

    public int CountOnlineUsers(IEnumerable<int> userIds)
    {
        return userIds.Count(IsOnline);
    }
}
