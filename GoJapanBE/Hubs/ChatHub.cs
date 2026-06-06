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

    public ChatHub(IChatService chatService, IUserService userService)
    {
        _chatService = chatService;
        _userService = userService;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = GetCurrentUserId();
        if (!string.IsNullOrEmpty(userId))
        {
            await _userService.SetOnlineStatusAsync(userId, true);

            var role = Context.User?.FindFirst("Role")?.Value;
            if (role != Roles.Admin)
            {
                var user = await _userService.GetByIdAsync(userId);
                var adminId = await _chatService.GetAdminIdAsync();
                if (!string.IsNullOrEmpty(adminId))
                {
                    await Clients.User(adminId).SendAsync("UserOnlineStatusChanged", new
                    {
                        userId,
                        isOnline = true,
                        fullName = user?.FullName ?? user?.Username ?? userId
                    });
                }
            }
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetCurrentUserId();
        if (!string.IsNullOrEmpty(userId))
        {
            await _userService.SetOnlineStatusAsync(userId, false);

            var role = Context.User?.FindFirst("Role")?.Value;
            if (role != Roles.Admin)
            {
                var user = await _userService.GetByIdAsync(userId);
                var adminId = await _chatService.GetAdminIdAsync();
                if (!string.IsNullOrEmpty(adminId))
                {
                    await Clients.User(adminId).SendAsync("UserOnlineStatusChanged", new
                    {
                        userId,
                        isOnline = false,
                        fullName = user?.FullName ?? user?.Username ?? userId
                    });
                }
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task SendMessage(string receiverId, string content)
    {
        var senderId = GetCurrentUserId();

        if (string.IsNullOrWhiteSpace(senderId))
            throw new HubException("Không xác định được người gửi.");

        if (string.IsNullOrWhiteSpace(content))
            throw new HubException("Nội dung tin nhắn không được để trống.");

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

        if (_chatService.ShouldTriggerBot(content))
        {
            var botMessage = _chatService.CreateBotReply(senderId, content);
            await _chatService.SaveMessageAsync(botMessage);
            var botDto = _chatService.MapToDto(botMessage);
            await Clients.User(senderId).SendAsync("ReceiveMessage", botDto);
        }
    }

    private string? GetCurrentUserId() =>
        Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? Context.User?.FindFirst("UserId")?.Value;
}
