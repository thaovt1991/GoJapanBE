using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>API lịch học live phía học viên — xem lịch và tự đăng ký/hủy đăng ký buổi học.</summary>
[ApiController]
[Route("api/live-sessions")]
[Authorize(Roles = Roles.Student)]
public class LiveSessionsController : ControllerBase
{
    private readonly ILiveSessionService _liveSessionService;

    public LiveSessionsController(ILiveSessionService liveSessionService)
    {
        _liveSessionService = liveSessionService;
    }

    /// <summary>GET /api/live-sessions?from=&amp;to= — Buổi học của các khóa đã được duyệt trong khoảng thời gian.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var items = await _liveSessionService.ListForStudentAsync(userId, from, to);
        return Ok(items);
    }

    /// <summary>GET /api/live-sessions/my-upcoming — Các buổi đã đăng ký sắp diễn ra.</summary>
    [HttpGet("my-upcoming")]
    public async Task<IActionResult> MyUpcoming([FromQuery] int limit = 5)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var items = await _liveSessionService.ListMyUpcomingAsync(userId, limit);
        return Ok(items);
    }

    /// <summary>POST /api/live-sessions/{id}/register — Đăng ký buổi học (không cần duyệt).</summary>
    [HttpPost("{id}/register")]
    public async Task<IActionResult> Register(string id)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, session) = await _liveSessionService.RegisterAsync(userId, id);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đăng ký buổi học thành công.", session });
    }

    /// <summary>DELETE /api/live-sessions/{id}/register — Hủy đăng ký (chỉ trước giờ bắt đầu).</summary>
    [HttpDelete("{id}/register")]
    public async Task<IActionResult> Unregister(string id)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, session) = await _liveSessionService.UnregisterAsync(userId, id);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã hủy đăng ký buổi học.", session });
    }
}
