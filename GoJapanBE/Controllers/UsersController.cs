using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GoJapanBE.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet("my-courses/{userId}")]
    [Authorize]
    public async Task<IActionResult> GetMyCourses(string userId)
    {
        var currentUserId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value;

        if (string.IsNullOrEmpty(currentUserId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        if (role != Roles.Admin && currentUserId != userId)
            return StatusCode(403, new ApiErrorResponse("Bạn không có quyền xem dữ liệu này."));

        var courses = await _userService.GetEnrolledCoursesAsync(userId);
        return Ok(courses);
    }
}
