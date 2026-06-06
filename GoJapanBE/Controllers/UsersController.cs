using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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

    [HttpGet("profile/{userId}")]
    [Authorize]
    public async Task<IActionResult> GetProfile(string userId)
    {
        var currentUserId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value;

        if (string.IsNullOrEmpty(currentUserId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        if (role != Roles.Admin && currentUserId != userId)
            return StatusCode(403, new ApiErrorResponse("Bạn không có quyền xem hồ sơ này."));

        var profile = await _userService.GetProfileAsync(userId);
        if (profile is null)
            return NotFound(new ApiErrorResponse("Không tìm thấy người dùng."));

        return Ok(profile);
    }

    [HttpPut("current-course")]
    [Authorize]
    public async Task<IActionResult> UpdateCurrentCourse([FromBody] UpdateCurrentCourseRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        if (string.IsNullOrWhiteSpace(request.CourseId))
            return BadRequest(new ApiErrorResponse("CourseId không hợp lệ."));

        await _userService.UpdateCurrentCourseIdAsync(userId, request.CourseId);
        return Ok(new { message = "Đã cập nhật khóa học đang học." });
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
