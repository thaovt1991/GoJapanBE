using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>API theo dõi tiến độ học tập của học viên.</summary>
[ApiController]
[Route("api/progress")]
[Authorize]
public class ProgressController : ControllerBase
{
    private readonly IProgressService _progressService;

    public ProgressController(IProgressService progressService)
    {
        _progressService = progressService;
    }

    /// <summary>
    /// GET /api/progress/{courseId}
    /// Lấy tiến độ — tự khởi tạo nếu chưa có (CurrentLessonId = bài đầu tiên).
    /// </summary>
    [HttpGet("{courseId}")]
    public async Task<IActionResult> GetProgress(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, progress) = await _progressService.GetOrCreateProgressAsync(userId, courseId, role);
        if (!success)
            return StatusCode(403, new ApiErrorResponse(error!));

        return Ok(progress);
    }

    /// <summary>POST /api/progress/update-current — Bookmark bài học đang xem.</summary>
    [HttpPost("update-current")]
    public async Task<IActionResult> UpdateCurrentLesson([FromBody] UpdateCurrentLessonRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, progress) = await _progressService.UpdateCurrentLessonAsync(
            userId, request.CourseId, request.LessonId, role);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(progress);
    }

    /// <summary>POST /api/progress/complete-lesson — Đánh dấu hoàn thành + tính lại %.</summary>
    [HttpPost("complete-lesson")]
    public async Task<IActionResult> CompleteLesson([FromBody] CompleteLessonRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (completeSuccess, completeError, completeProgress) = await _progressService.CompleteLessonAsync(
            userId, request.CourseId, request.LessonId, role);

        if (!completeSuccess)
            return BadRequest(new ApiErrorResponse(completeError!));

        return Ok(completeProgress);
    }
}
