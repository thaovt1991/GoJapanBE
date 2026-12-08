namespace GoJapanBE.Hubs;

/// <summary>
/// Theo dõi các kết nối SignalR đang mở của từng user (lưu trong RAM).
/// Một user có thể mở nhiều tab → chỉ coi là Online khi còn ít nhất 1 kết nối.
/// Lưu ý: chỉ đúng khi chạy 1 instance server; nhiều instance cần chuyển sang Redis.
/// </summary>
public class PresenceTracker
{
    private readonly Dictionary<string, HashSet<string>> _connections = new();
    private readonly object _lock = new();

    /// <summary>Thêm kết nối. Trả về true nếu đây là kết nối đầu tiên (user vừa chuyển sang Online).</summary>
    public bool UserConnected(string userId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(userId, out var set))
            {
                set = new HashSet<string>();
                _connections[userId] = set;
            }

            set.Add(connectionId);
            return set.Count == 1;
        }
    }

    /// <summary>Gỡ kết nối. Trả về true nếu đây là kết nối cuối cùng (user vừa chuyển sang Offline).</summary>
    public bool UserDisconnected(string userId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(userId, out var set))
                return false;

            set.Remove(connectionId);
            if (set.Count > 0)
                return false;

            _connections.Remove(userId);
            return true;
        }
    }

    public bool IsOnline(string userId)
    {
        lock (_lock)
        {
            return _connections.ContainsKey(userId);
        }
    }
}
