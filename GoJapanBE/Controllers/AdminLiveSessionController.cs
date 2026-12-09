using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>API quản lý lịch học live phía Admin.</summary>
[ApiController]
[Route("api/admin/live-sessions")]
[Authorize(Roles = Roles.Admin)]
public class AdminLiveSessionController : ControllerBase
{
    private readonly ILiveSessionService _liveSessionService;

    public AdminLiveSessionController(ILiveSessionService liveSessionService)
    {
        _liveSessionService = liveSessionService;
    }

    /// <summary>GET /api/admin/live-sessions?from=&amp;to=&amp;courseId=</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] DateTime from,
        [FromQuery] DateTime to,
        [FromQuery] string? courseId = null)
    {
        var items = await _liveSessionService.ListAdminAsync(from, to, courseId);
        return Ok(items);
    }

    /// <summary>POST /api/admin/live-sessions — Tạo một hoặc nhiều buổi (lịch lặp).</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateLiveSessionsRequest request)
    {
        var (success, error, sessions) = await _liveSessionService.CreateAsync(request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(sessions);
    }

    /// <summary>PUT /api/admin/live-sessions/{id}</summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateLiveSessionRequest request)
    {
        var (success, error, session) = await _liveSessionService.UpdateAsync(id, request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(session);
    }

    /// <summary>POST /api/admin/live-sessions/{id}/cancel — Hủy buổi học (giữ lại để học viên thấy).</summary>
    [HttpPost("{id}/cancel")]
    public async Task<IActionResult> Cancel(string id)
    {
        var (success, error) = await _liveSessionService.SetCancelledAsync(id, true);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã hủy buổi học." });
    }

    /// <summary>POST /api/admin/live-sessions/{id}/restore — Mở lại buổi học đã hủy.</summary>
    [HttpPost("{id}/restore")]
    public async Task<IActionResult> Restore(string id)
    {
        var (success, error) = await _liveSessionService.SetCancelledAsync(id, false);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã mở lại buổi học." });
    }

    /// <summary>DELETE /api/admin/live-sessions/{id}?series=true — Xóa buổi (hoặc buổi này và các buổi sau trong chuỗi).</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, [FromQuery] bool series = false)
    {
        var (success, error, deletedCount) = await _liveSessionService.DeleteAsync(id, series);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = $"Đã xóa {deletedCount} buổi học.", deletedCount });
    }

    /// <summary>GET /api/admin/live-sessions/{id}/attendees</summary>
    [HttpGet("{id}/attendees")]
    public async Task<IActionResult> Attendees(string id)
    {
        var items = await _liveSessionService.GetAttendeesAsync(id);
        if (items is null)
            return NotFound(new ApiErrorResponse("Buổi học không tồn tại."));

        return Ok(items);
    }
}
