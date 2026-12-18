using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>
/// Admin quản lý bài luyện nghe, chữ Kanji, bài tập Kanji, bài đọc hiểu, bài ngữ pháp của khóa học, và đánh giá bài tập học viên nộp.
/// Route: /api/admin/courses/{courseId}/listening, .../kanji, .../kanji-exercise, .../reading, .../grammar, .../practice-submissions
/// </summary>
[ApiController]
[Route("api/admin/courses/{courseId}")]
[Authorize(Roles = Roles.Admin)]
public class AdminPracticeController : ControllerBase
{
    private readonly IPracticeService _practiceService;
    private readonly IPracticeSubmissionService _submissionService;

    public AdminPracticeController(IPracticeService practiceService, IPracticeSubmissionService submissionService)
    {
        _practiceService = practiceService;
        _submissionService = submissionService;
    }

    // ── Luyện nghe ──

    [HttpGet("listening")]
    public async Task<IActionResult> ListListening(string courseId) =>
        Ok(await _practiceService.ListAdminListeningAsync(courseId));

    [HttpGet("listening/{id}")]
    public async Task<IActionResult> GetListening(string courseId, string id)
    {
        var item = await _practiceService.GetAdminListeningAsync(courseId, id);
        return item is null ? NotFound(new ApiErrorResponse("Không tìm thấy bài luyện nghe.")) : Ok(item);
    }

    [HttpPost("listening")]
    public async Task<IActionResult> CreateListening(string courseId, [FromBody] UpsertListeningRequest request)
    {
        var (success, error, response) = await _practiceService.CreateListeningAsync(courseId, request);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }

    [HttpPut("listening/{id}")]
    public async Task<IActionResult> UpdateListening(string courseId, string id, [FromBody] UpsertListeningRequest request)
    {
        var (success, error, response) = await _practiceService.UpdateListeningAsync(courseId, id, request);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }

    [HttpDelete("listening/{id}")]
    public async Task<IActionResult> DeleteListening(string courseId, string id)
    {
        var (success, error) = await _practiceService.DeleteListeningAsync(courseId, id);
        return success ? Ok(new { message = "Đã xóa bài luyện nghe." }) : BadRequest(new ApiErrorResponse(error!));
    }

    // ── Kanji ──

    [HttpGet("kanji")]
    public async Task<IActionResult> ListKanji(string courseId) =>
        Ok(await _practiceService.ListAdminKanjiAsync(courseId));

    [HttpPost("kanji")]
    public async Task<IActionResult> CreateKanji(string courseId, [FromBody] UpsertKanjiRequest request)
    {
        var (success, error, response) = await _practiceService.CreateKanjiAsync(courseId, request);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }

    [HttpPut("kanji/{id}")]
    public async Task<IActionResult> UpdateKanji(string courseId, string id, [FromBody] UpsertKanjiRequest request)
    {
        var (success, error, response) = await _practiceService.UpdateKanjiAsync(courseId, id, request);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }

    [HttpDelete("kanji/{id}")]
    public async Task<IActionResult> DeleteKanji(string courseId, string id)
    {
        var (success, error) = await _practiceService.DeleteKanjiAsync(courseId, id);
        return success ? Ok(new { message = "Đã xóa chữ Kanji." }) : BadRequest(new ApiErrorResponse(error!));
    }

    /// <summary>POST — Xóa nhiều chữ Kanji cùng lúc.</summary>
    [HttpPost("kanji/delete-many")]
    public async Task<IActionResult> DeleteManyKanji(string courseId, [FromBody] DeleteManyRequest request)
    {
        var (success, error, deleted) = await _practiceService.DeleteManyKanjiAsync(courseId, request.Ids);
        return success ? Ok(new { message = $"Đã xóa {deleted} chữ Kanji.", deleted }) : BadRequest(new ApiErrorResponse(error!));
    }

    // ── Đọc hiểu / Ngữ pháp / Bài tập Kanji: kind = reading | grammar | kanji-exercise ──

    [HttpGet("{kind:" + StudyArticleKinds.RouteConstraint + "}")]
    public async Task<IActionResult> ListArticles(string courseId, string kind) =>
        Ok(await _practiceService.ListAdminArticlesAsync(kind, courseId));

    [HttpGet("{kind:" + StudyArticleKinds.RouteConstraint + "}/{id}")]
    public async Task<IActionResult> GetArticle(string courseId, string kind, string id)
    {
        var item = await _practiceService.GetAdminArticleAsync(kind, courseId, id);
        return item is null ? NotFound(new ApiErrorResponse($"Không tìm thấy {StudyArticleKinds.Label(kind)}.")) : Ok(item);
    }

    [HttpPost("{kind:" + StudyArticleKinds.RouteConstraint + "}")]
    public async Task<IActionResult> CreateArticle(string courseId, string kind, [FromBody] UpsertStudyArticleRequest request)
    {
        var (success, error, response) = await _practiceService.CreateArticleAsync(kind, courseId, request);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }

    [HttpPut("{kind:" + StudyArticleKinds.RouteConstraint + "}/{id}")]
    public async Task<IActionResult> UpdateArticle(string courseId, string kind, string id, [FromBody] UpsertStudyArticleRequest request)
    {
        var (success, error, response) = await _practiceService.UpdateArticleAsync(kind, courseId, id, request);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }

    [HttpDelete("{kind:" + StudyArticleKinds.RouteConstraint + "}/{id}")]
    public async Task<IActionResult> DeleteArticle(string courseId, string kind, string id)
    {
        var (success, error) = await _practiceService.DeleteArticleAsync(kind, courseId, id);
        return success ? Ok(new { message = $"Đã xóa {StudyArticleKinds.Label(kind)}." }) : BadRequest(new ApiErrorResponse(error!));
    }

    // ── Bài tập học viên đã nộp ──

    /// <summary>GET — Danh sách bài nộp (lọc loại, bài, học viên, trạng thái đánh giá).</summary>
    [HttpGet("practice-submissions")]
    public async Task<IActionResult> ListSubmissions(string courseId, [FromQuery] AdminPracticeSubmissionsQuery query) =>
        Ok(await _submissionService.ListAdminAsync(courseId, query));

    [HttpGet("practice-submissions/{submissionId}")]
    public async Task<IActionResult> GetSubmission(string courseId, string submissionId)
    {
        var item = await _submissionService.GetAdminAsync(courseId, submissionId);
        return item is null ? NotFound(new ApiErrorResponse("Không tìm thấy bài nộp.")) : Ok(item);
    }

    /// <summary>PUT — Giáo viên chấm điểm / nhận xét bài nộp.</summary>
    [HttpPut("practice-submissions/{submissionId}/review")]
    public async Task<IActionResult> ReviewSubmission(string courseId, string submissionId, [FromBody] ReviewPracticeSubmissionRequest request)
    {
        var reviewerId = User.FindFirst("UserId")?.Value ?? string.Empty;
        var (success, error, response) = await _submissionService.ReviewAsync(courseId, submissionId, reviewerId, request);
        return success ? Ok(response) : BadRequest(new ApiErrorResponse(error!));
    }
}
