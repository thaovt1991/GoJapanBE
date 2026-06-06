using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

[ApiController]
[Route("api/chat")]
[Authorize]
public class ChatController : ControllerBase
{
    private readonly IChatService _chatService;

    public ChatController(IChatService chatService)
    {
        _chatService = chatService;
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetHistory([FromQuery] string userId, [FromQuery] string adminId)
    {
        var currentUserId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value;

        if (string.IsNullOrEmpty(currentUserId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        if (role != Roles.Admin && currentUserId != userId)
            return StatusCode(403, new ApiErrorResponse("Bạn không có quyền xem lịch sử chat này."));

        var history = await _chatService.GetHistoryAsync(userId, adminId);
        return Ok(history);
    }

    [HttpGet("admin-id")]
    [AllowAnonymous]
    public async Task<IActionResult> GetAdminId()
    {
        var adminId = await _chatService.GetAdminIdAsync();
        if (adminId is null)
            return NotFound(new ApiErrorResponse("Không tìm thấy tài khoản Admin."));

        return Ok(new { adminId });
    }

    [HttpGet("contacts")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> GetContacts()
    {
        var adminId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(adminId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var contacts = await _chatService.GetContactsForAdminAsync(adminId);
        return Ok(contacts);
    }
}
