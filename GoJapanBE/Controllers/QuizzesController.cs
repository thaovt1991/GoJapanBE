using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

[ApiController]
[Route("api/courses/{courseId}/quizzes")]
[Authorize]
public class QuizzesController : ControllerBase
{
    private readonly IQuizService _quizService;

    public QuizzesController(IQuizService quizService)
    {
        _quizService = quizService;
    }

    [HttpGet]
    public async Task<IActionResult> List(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, quizzes) = await _quizService.ListStudentQuizzesAsync(courseId, userId, role);
        if (!success)
            return StatusCode(403, new ApiErrorResponse(error!));

        return Ok(quizzes);
    }

    [HttpPost("{quizId}/start")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Start(string courseId, string quizId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, take) = await _quizService.StartAttemptAsync(courseId, quizId, userId);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(take);
    }

    [HttpGet("{quizId}/attempts/{attemptId}")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> GetInProgress(string courseId, string quizId, string attemptId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, take) = await _quizService.GetInProgressAttemptAsync(courseId, quizId, attemptId, userId);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(take);
    }

    [HttpPost("{quizId}/attempts/{attemptId}/submit")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Submit(
        string courseId, string quizId, string attemptId, [FromBody] SubmitQuizRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, result) = await _quizService.SubmitAttemptAsync(courseId, quizId, attemptId, userId, request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(result);
    }

    [HttpGet("{quizId}/attempts/{attemptId}/result")]
    public async Task<IActionResult> GetResult(string courseId, string quizId, string attemptId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, result) = await _quizService.GetAttemptResultAsync(courseId, quizId, attemptId, userId, role);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(result);
    }

    [HttpGet("{quizId}/my-attempts")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> MyAttempts(string courseId, string quizId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, attempts) = await _quizService.GetMyAttemptsAsync(courseId, quizId, userId);
        if (!success)
            return StatusCode(403, new ApiErrorResponse(error!));

        return Ok(attempts);
    }

    /// <summary>GET /api/courses/{courseId}/quizzes/history — lịch sử đã nộp của học viên trong khóa.</summary>
    [HttpGet("history")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> MyCourseHistory(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, items) = await _quizService.GetStudentCourseHistoryAsync(courseId, userId);
        if (!success)
            return StatusCode(403, new ApiErrorResponse(error!));

        return Ok(items);
    }
}
