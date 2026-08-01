using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

[ApiController]
[Route("api/admin/courses/{courseId}/quizzes")]
[Authorize(Roles = Roles.Admin)]
public class AdminQuizController : ControllerBase
{
    private readonly IQuizService _quizService;

    public AdminQuizController(IQuizService quizService)
    {
        _quizService = quizService;
    }

    [HttpGet]
    public async Task<IActionResult> List(string courseId)
    {
        var quizzes = await _quizService.ListAdminQuizzesAsync(courseId);
        return Ok(quizzes);
    }

    [HttpGet("{quizId}")]
    public async Task<IActionResult> Get(string courseId, string quizId)
    {
        var quiz = await _quizService.GetAdminQuizAsync(courseId, quizId);
        if (quiz is null)
            return NotFound(new ApiErrorResponse("Không tìm thấy bài kiểm tra."));

        return Ok(quiz);
    }

    [HttpPost]
    public async Task<IActionResult> Create(string courseId, [FromBody] CreateQuizRequest request)
    {
        var (success, error, response) = await _quizService.CreateQuizAsync(courseId, request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return CreatedAtAction(nameof(Get), new { courseId, quizId = response!.Id }, response);
    }

    [HttpPut("{quizId}")]
    public async Task<IActionResult> Update(string courseId, string quizId, [FromBody] UpdateQuizRequest request)
    {
        var (success, error, response) = await _quizService.UpdateQuizAsync(courseId, quizId, request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(response);
    }

    [HttpDelete("{quizId}")]
    public async Task<IActionResult> Delete(string courseId, string quizId)
    {
        var (success, error) = await _quizService.DeleteQuizAsync(courseId, quizId);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã xóa bài kiểm tra." });
    }

    /// <summary>
    /// GET /api/admin/courses/{courseId}/quizzes/attempts
    /// Lịch sử làm bài theo khóa — lọc ngày nộp, bài kiểm tra, tên học viên.
    /// </summary>
    [HttpGet("attempts")]
    public async Task<IActionResult> ListAttempts(
        string courseId,
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null,
        [FromQuery] string? quizId = null,
        [FromQuery] string? studentSearch = null)
    {
        var (success, error, items) = await _quizService.GetAdminCourseAttemptsAsync(
            courseId, dateFrom, dateTo, quizId, studentSearch);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(items);
    }
}
