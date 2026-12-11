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
    private readonly IUserAvatarService _avatarService;

    public UsersController(IUserService userService, IUserAvatarService avatarService)
    {
        _userService = userService;
        _avatarService = avatarService;
    }

    /// <summary>POST — Người dùng đang đăng nhập tải lên / đổi ảnh đại diện của chính mình (tối đa 5 MB).</summary>
    [HttpPost("me/avatar")]
    [Authorize]
    [RequestSizeLimit(6_291_456)] // 6 MB (chừa phần header multipart)
    [RequestFormLimits(MultipartBodyLengthLimit = 6_291_456)]
    public async Task<IActionResult> UploadAvatar(IFormFile file)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, avatarUrl) = await _avatarService.UploadAsync(userId, file);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new AvatarResponse(avatarUrl!));
    }

    /// <summary>DELETE — Gỡ ảnh đại diện của chính mình.</summary>
    [HttpDelete("me/avatar")]
    [Authorize]
    public async Task<IActionResult> RemoveAvatar()
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error) = await _avatarService.RemoveAsync(userId);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã gỡ ảnh đại diện." });
    }

    /// <summary>PUT — Người dùng đang đăng nhập cập nhật hồ sơ của chính mình (họ tên, ngày sinh, giới tính).</summary>
    [HttpPut("me")]
    [Authorize]
    public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateMyProfileRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, profile) = await _userService.UpdateMyProfileAsync(userId, request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(profile);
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
