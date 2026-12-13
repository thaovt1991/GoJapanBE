using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>
/// Học viên (đã đăng ký khóa) hoặc Admin xem bài luyện nghe / Kanji / đọc hiểu / ngữ pháp trong trang học.
/// Route: /api/courses/{courseId}/listening, .../kanji, .../reading, .../grammar
/// </summary>
[ApiController]
[Route("api/courses/{courseId}")]
[Authorize]
public class PracticeController : ControllerBase
{
    private readonly IPracticeService _practiceService;

    public PracticeController(IPracticeService practiceService)
    {
        _practiceService = practiceService;
    }

    [HttpGet("listening")]
    public async Task<IActionResult> ListListening(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, items) = await _practiceService.ListStudentListeningAsync(courseId, userId, role);
        return success ? Ok(items) : StatusCode(403, new ApiErrorResponse(error!));
    }

    [HttpGet("kanji")]
    public async Task<IActionResult> ListKanji(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, items) = await _practiceService.ListStudentKanjiAsync(courseId, userId, role);
        return success ? Ok(items) : StatusCode(403, new ApiErrorResponse(error!));
    }

    /// <summary>Bài đọc hiểu / ngữ pháp đã công bố — kind = reading | grammar.</summary>
    [HttpGet("{kind:" + StudyArticleKinds.RouteConstraint + "}")]
    public async Task<IActionResult> ListArticles(string courseId, string kind)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, items) = await _practiceService.ListStudentArticlesAsync(kind, courseId, userId, role);
        return success ? Ok(items) : StatusCode(403, new ApiErrorResponse(error!));
    }
}
