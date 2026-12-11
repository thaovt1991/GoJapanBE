using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IChatService
{
    Task<ChatMessage> SaveMessageAsync(ChatMessage message);
    Task<List<ChatMessageDto>> GetHistoryAsync(string userId, string adminId);
    Task<List<ChatContactDto>> GetContactsForAdminAsync(string adminId);
    Task<string?> GetAdminIdAsync();
    ChatMessageDto MapToDto(ChatMessage message);
    bool ShouldTriggerBot(string content);
    ChatMessage CreateBotReply(string receiverId, string userContent);
}

public class ChatService : IChatService
{
    private readonly IMongoDbContext _context;

    public ChatService(IMongoDbContext context)
    {
        _context = context;
    }

    public async Task<ChatMessage> SaveMessageAsync(ChatMessage message)
    {
        message.Timestamp = DateTime.UtcNow;
        await _context.ChatMessages.InsertOneAsync(message);
        return message;
    }

    public async Task<List<ChatMessageDto>> GetHistoryAsync(string userId, string adminId)
    {
        var filter = Builders<ChatMessage>.Filter.Or(
            Builders<ChatMessage>.Filter.And(
                Builders<ChatMessage>.Filter.Eq(m => m.SenderId, userId),
                Builders<ChatMessage>.Filter.Eq(m => m.ReceiverId, adminId)),
            Builders<ChatMessage>.Filter.And(
                Builders<ChatMessage>.Filter.Eq(m => m.SenderId, adminId),
                Builders<ChatMessage>.Filter.Eq(m => m.ReceiverId, userId)),
            Builders<ChatMessage>.Filter.And(
                Builders<ChatMessage>.Filter.Eq(m => m.SenderId, ChatConstants.BotSystemId),
                Builders<ChatMessage>.Filter.Eq(m => m.ReceiverId, userId)));

        var messages = await _context.ChatMessages
            .Find(filter)
            .SortByDescending(m => m.Timestamp)
            .ToListAsync();

        return messages.Select(MapToDto).ToList();
    }

    public async Task<List<ChatContactDto>> GetContactsForAdminAsync(string adminId)
    {
        var messages = await _context.ChatMessages
            .Find(m => m.SenderId == adminId || m.ReceiverId == adminId)
            .SortByDescending(m => m.Timestamp)
            .ToListAsync();

        var userIds = messages
            .Select(m => m.SenderId == adminId ? m.ReceiverId : m.SenderId)
            .Where(id => id != adminId && id != ChatConstants.BotSystemId)
            .Distinct()
            .ToList();

        var contacts = new List<ChatContactDto>();
        foreach (var userId in userIds)
        {
            var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
            var lastAt = messages
                .Where(m =>
                    (m.SenderId == userId && m.ReceiverId == adminId) ||
                    (m.SenderId == adminId && m.ReceiverId == userId))
                .MaxBy(m => m.Timestamp)?.Timestamp;

            contacts.Add(new ChatContactDto(
                userId,
                user?.Username,
                user?.FullName,
                user?.IsOnline ?? false,
                lastAt,
                user?.AvatarUrl));
        }

        return contacts.OrderByDescending(c => c.LastMessageAt).ToList();
    }

    public async Task<string?> GetAdminIdAsync()
    {
        var admin = await _context.Users
            .Find(u => u.Role == Roles.Admin)
            .FirstOrDefaultAsync();
        return admin?.Id;
    }

    public ChatMessageDto MapToDto(ChatMessage message) =>
        new(message.Id, message.SenderId, message.ReceiverId, message.Content, message.Timestamp, message.IsFromBot);

    public bool ShouldTriggerBot(string content)
    {
        var normalized = content.ToLowerInvariant();
        return normalized.Contains("học phí") || normalized.Contains("khóa học");
    }

    public ChatMessage CreateBotReply(string receiverId, string userContent)
    {
        var normalized = userContent.ToLowerInvariant();
        var reply = normalized.Contains("học phí")
            ? "💡 Học phí các khóa học được liệt kê tại trang Khóa học. Bạn có thể xem chi tiết giá từng khóa và đăng ký trực tiếp trên hệ thống. Admin sẽ hỗ trợ thêm nếu bạn cần!"
            : "📚 Bạn có thể xem danh sách khóa học tiếng Nhật tại trang Khóa học. Sau khi đăng ký, vào Dashboard để bắt đầu học ngay!";

        return new ChatMessage
        {
            SenderId = ChatConstants.BotSystemId,
            ReceiverId = receiverId,
            Content = reply,
            IsFromBot = true
        };
    }
}
