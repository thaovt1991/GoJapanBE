using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace GoJapanBE.Hubs;

[Authorize]
public class ChatHub : Hub
{
    private readonly IChatService _chatService;
    private readonly IUserService _userService;
    private readonly PresenceTracker _presence;

    public ChatHub(IChatService chatService, IUserService userService, PresenceTracker presence)
    {
        _chatService = chatService;
        _userService = userService;
        _presence = presence;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = GetCurrentUserId();
        if (!string.IsNullOrEmpty(userId))
        {
            var role = Context.User?.FindFirst("Role")?.Value;

            // ── Admin kết nối → tự động vào nhóm AdminGroup để nhận thông báo tập trung ──
            if (role == Roles.Admin)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, ChatConstants.AdminGroup);
            }

            // Chỉ cập nhật Online khi đây là kết nối ĐẦU TIÊN của user (mở thêm tab không cần báo lại)
            if (_presence.UserConnected(userId, Context.ConnectionId))
            {
                await UpdatePresenceAsync(userId, role);
            }
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetCurrentUserId();
        if (!string.IsNullOrEmpty(userId))
        {
            var role = Context.User?.FindFirst("Role")?.Value;

            if (role == Roles.Admin)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, ChatConstants.AdminGroup);
            }

            // Chỉ chuyển Offline khi user không còn kết nối nào (đã đóng hết tab)
            if (_presence.UserDisconnected(userId, Context.ConnectionId))
            {
                await UpdatePresenceAsync(userId, role);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Ghi trạng thái Online/Offline hiện tại (lấy từ PresenceTracker để tránh ghi sai thứ tự
    /// khi connect/disconnect xảy ra gần nhau) và báo cho Admin nếu là học viên.
    /// </summary>
    private async Task UpdatePresenceAsync(string userId, string? role)
    {
        var isOnline = _presence.IsOnline(userId);
        await _userService.SetOnlineStatusAsync(userId, isOnline);

        if (role == Roles.Admin) return;

        var user = await _userService.GetByIdAsync(userId);
        var adminId = await _chatService.GetAdminIdAsync();
        if (!string.IsNullOrEmpty(adminId))
        {
            await Clients.User(adminId).SendAsync("UserOnlineStatusChanged", new
            {
                userId,
                isOnline,
                fullName = user?.FullName ?? user?.Username ?? userId
            });
        }
    }

    public async Task SendMessage(string receiverId, string content)
    {
        var senderId = GetCurrentUserId();

        if (string.IsNullOrWhiteSpace(senderId))
            throw new HubException("Không xác định được người gửi.");

        if (string.IsNullOrWhiteSpace(content))
            throw new HubException("Nội dung tin nhắn không được để trống.");

        var role = Context.User?.FindFirst("Role")?.Value ?? string.Empty;
        var sender = await _userService.GetByIdAsync(senderId);
        var senderName = sender?.FullName ?? sender?.Username ?? "Người dùng";

        var message = new Models.ChatMessage
        {
            SenderId = senderId,
            ReceiverId = receiverId,
            Content = content.Trim(),
            IsFromBot = false
        };

        await _chatService.SaveMessageAsync(message);
        var dto = _chatService.MapToDto(message);

        await Clients.User(receiverId).SendAsync("ReceiveMessage", dto);
        await Clients.Caller.SendAsync("ReceiveMessage", dto);

        // ── Chiều Học viên → Admin: thông báo tới toàn bộ AdminGroup ──
        if (role == Roles.Student)
        {
            var adminNotification = new AdminNotificationDto(
                "Chat",
                senderName,
                TruncateContent(content),
                message.Timestamp,
                senderId);

            await Clients.Group(ChatConstants.AdminGroup)
                .SendAsync("ReceiveAdminNotification", adminNotification);
        }
        // ── Chiều Admin → Học viên: gửi đích danh theo ReceiverId ──
        else if (role == Roles.Admin)
        {
            var studentNotification = new StudentNotificationDto(
                "New_Message",
                "Quản trị viên",
                TruncateContent(content),
                message.Timestamp);

            await Clients.User(receiverId)
                .SendAsync("ReceiveStudentNotification", studentNotification);
        }

        // ── Chatbot tự động phản hồi khi chứa từ khóa "học phí", "khóa học" ──
        if (_chatService.ShouldTriggerBot(content))
        {
            var botMessage = _chatService.CreateBotReply(senderId, content);
            await _chatService.SaveMessageAsync(botMessage);
            var botDto = _chatService.MapToDto(botMessage);

            await Clients.User(senderId).SendAsync("ReceiveMessage", botDto);

            var botNotification = new StudentNotificationDto(
                "New_Message",
                "Bot Hệ thống",
                TruncateContent(botMessage.Content),
                botMessage.Timestamp);

            await Clients.User(senderId)
                .SendAsync("ReceiveStudentNotification", botNotification);
        }
    }

    private static string TruncateContent(string content, int maxLength = 120) =>
        content.Length <= maxLength ? content : content[..maxLength] + "…";

    private string? GetCurrentUserId() =>
        Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? Context.User?.FindFirst("UserId")?.Value;
}
