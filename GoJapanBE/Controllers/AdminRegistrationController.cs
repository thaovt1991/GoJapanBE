using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>API phê duyệt đơn đăng ký khóa học phía Admin.</summary>
[ApiController]
[Route("api/admin/registrations")]
[Authorize(Roles = Roles.Admin)]
public class AdminRegistrationController : ControllerBase
{
    private readonly IRegistrationService _registrationService;

    public AdminRegistrationController(IRegistrationService registrationService)
    {
        _registrationService = registrationService;
    }

    /// <summary>GET /api/admin/registrations/pending — Danh sách đơn chờ duyệt (phân trang).</summary>
    [HttpGet("pending")]
    public async Task<IActionResult> GetPending(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10)
    {
        var result = await _registrationService.GetPendingRegistrationsAsync(pageNumber, pageSize);
        return Ok(result);
    }

    /// <summary>POST /api/admin/registrations/approve/{id} — Duyệt đơn + $addToSet EnrolledCourseIds.</summary>
    [HttpPost("approve/{id}")]
    public async Task<IActionResult> Approve(string id)
    {
        var (success, error) = await _registrationService.ApproveAsync(id);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã phê duyệt đơn đăng ký." });
    }

    /// <summary>POST /api/admin/registrations/reject/{id} — Từ chối đơn đăng ký.</summary>
    [HttpPost("reject/{id}")]
    public async Task<IActionResult> Reject(string id)
    {
        var (success, error) = await _registrationService.RejectAsync(id);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã từ chối đơn đăng ký." });
    }
}
