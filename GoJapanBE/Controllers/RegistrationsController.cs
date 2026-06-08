using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>API đăng ký khóa học phía học viên (chờ Admin duyệt).</summary>
[ApiController]
[Route("api/registrations")]
[Authorize(Roles = Roles.Student)]
public class RegistrationsController : ControllerBase
{
    private readonly IRegistrationService _registrationService;

    public RegistrationsController(IRegistrationService registrationService)
    {
        _registrationService = registrationService;
    }

    /// <summary>POST /api/registrations/join/{courseId} — Gửi đơn đăng ký chờ duyệt.</summary>
    [HttpPost("join/{courseId}")]
    public async Task<IActionResult> JoinCourse(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, registration) = await _registrationService.JoinCourseAsync(userId, courseId);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã gửi đơn đăng ký. Vui lòng chờ Admin phê duyệt.", registration });
    }

    /// <summary>GET /api/registrations/my — Trạng thái đơn đăng ký của học viên hiện tại.</summary>
    [HttpGet("my")]
    public async Task<IActionResult> GetMyRegistrations()
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var items = await _registrationService.GetMyRegistrationsAsync(userId);
        return Ok(items);
    }
}
