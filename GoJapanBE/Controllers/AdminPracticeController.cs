using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>
/// Admin quản lý bài luyện nghe và chữ Kanji của khóa học.
/// Route: /api/admin/courses/{courseId}/listening, /api/admin/courses/{courseId}/kanji
/// </summary>
[ApiController]
[Route("api/admin/courses/{courseId}")]
[Authorize(Roles = Roles.Admin)]
public class AdminPracticeController : ControllerBase
{
    private readonly IPracticeService _practiceService;

    public AdminPracticeController(IPracticeService practiceService)
    {
        _practiceService = practiceService;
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
}
