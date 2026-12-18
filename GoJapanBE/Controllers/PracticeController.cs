using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>
/// Học viên (đã đăng ký khóa) hoặc Admin xem bài luyện nghe / Kanji / đọc hiểu / ngữ pháp / bài tập Kanji trong trang học,
/// và làm / nộp bài tập.
/// Route: /api/courses/{courseId}/listening, .../kanji, .../reading, .../grammar, .../kanji-exercise, .../practice/...
/// </summary>
[ApiController]
[Route("api/courses/{courseId}")]
[Authorize]
public class PracticeController : ControllerBase
{
    private readonly IPracticeService _practiceService;
    private readonly IPracticeSubmissionService _submissionService;

    public PracticeController(IPracticeService practiceService, IPracticeSubmissionService submissionService)
    {
        _practiceService = practiceService;
        _submissionService = submissionService;
    }

    private string? UserId => User.FindFirst("UserId")?.Value;
    private string Role => User.FindFirst("Role")?.Value ?? string.Empty;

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

    /// <summary>Bài đọc hiểu / ngữ pháp / bài tập Kanji đã công bố — kind = reading | grammar | kanji-exercise.</summary>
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

    // ── Làm / nộp bài tập: kind = listening | reading | grammar | kanji-exercise ──

    /// <summary>POST — Bắt đầu làm bài tập (hoặc làm tiếp lượt đang dở còn hạn).</summary>
    [HttpPost("practice/{kind:" + PracticeKinds.RouteConstraint + "}/{exerciseId}/start")]
    public async Task<IActionResult> Start(string courseId, string kind, string exerciseId)
    {
        if (string.IsNullOrEmpty(UserId)) return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));
        var (success, error, response) = await _submissionService.StartAsync(courseId, kind, exerciseId, UserId, Role);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }

    /// <summary>PUT — Lưu nháp câu trả lời (hết giờ mà chưa nộp thì chấm theo bản nháp).</summary>
    [HttpPut("practice/submissions/{submissionId}/draft")]
    public async Task<IActionResult> SaveDraft(string courseId, string submissionId, [FromBody] PracticeAnswersRequest request)
    {
        if (string.IsNullOrEmpty(UserId)) return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));
        var (success, error) = await _submissionService.SaveDraftAsync(courseId, submissionId, UserId, request);
        return success ? Ok(new { message = "Đã lưu." }) : BadRequest(new ApiErrorResponse(error!));
    }

    /// <summary>POST — Nộp bài: trả kết quả kèm đáp án + giải thích.</summary>
    [HttpPost("practice/submissions/{submissionId}/submit")]
    public async Task<IActionResult> Submit(string courseId, string submissionId, [FromBody] PracticeAnswersRequest request)
    {
        if (string.IsNullOrEmpty(UserId)) return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));
        var (success, error, response) = await _submissionService.SubmitAsync(courseId, submissionId, UserId, request);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }

    /// <summary>GET — Các lượt làm bài tập của tôi trong khóa (lọc theo loại), mới nhất trước.</summary>
    [HttpGet("practice/submissions")]
    public async Task<IActionResult> ListMine(string courseId, [FromQuery] string? kind)
    {
        if (string.IsNullOrEmpty(UserId)) return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));
        var (success, error, items) = await _submissionService.ListMineAsync(courseId, kind, UserId, Role);
        return success ? Ok(items) : StatusCode(403, new ApiErrorResponse(error!));
    }

    /// <summary>GET — Kết quả một lượt đã nộp (đáp án, giải thích, nhận xét của giáo viên).</summary>
    [HttpGet("practice/submissions/{submissionId}")]
    public async Task<IActionResult> GetMine(string courseId, string submissionId)
    {
        if (string.IsNullOrEmpty(UserId)) return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));
        var (success, error, response) = await _submissionService.GetMineAsync(courseId, submissionId, UserId);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }
}
