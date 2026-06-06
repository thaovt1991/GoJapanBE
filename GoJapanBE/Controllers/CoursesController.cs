using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GoJapanBE.Controllers;

[ApiController]
[Route("api/courses")]
public class CoursesController : ControllerBase
{
    private readonly ICourseService _courseService;
    private readonly IUserService _userService;

    public CoursesController(ICourseService courseService, IUserService userService)
    {
        _courseService = courseService;
        _userService = userService;
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> CreateCourse([FromBody] CreateCourseRequest request)
    {
        var (success, error, response) = await _courseService.CreateCourseAsync(request);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return CreatedAtAction(nameof(GetLessons), new { courseId = response!.CourseId }, response);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetCourses()
    {
        var courses = await _courseService.GetAllCoursesAsync();
        return Ok(courses);
    }

    [HttpPost("enroll")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Enroll([FromBody] EnrollRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var success = await _userService.EnrollCourseAsync(userId, request.CourseId);
        if (!success)
            return NotFound(new ApiErrorResponse("Khóa học không tồn tại."));

        return Ok(new { message = "Đăng ký khóa học thành công." });
    }

    [HttpGet("{courseId}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> GetCourseDetail(string courseId)
    {
        var course = await _courseService.GetCourseDetailAsync(courseId);
        if (course is null)
            return NotFound(new ApiErrorResponse("Không tìm thấy khóa học."));

        return Ok(course);
    }

    [HttpPut("{courseId}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> UpdateCourse(string courseId, [FromBody] UpdateCourseRequest request)
    {
        var (success, error, response) = await _courseService.UpdateCourseAsync(courseId, request);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(response);
    }

    [HttpGet("{courseId}/lessons")]
    [Authorize]
    public async Task<IActionResult> GetLessons(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var lessons = await _courseService.GetLessonsWithContentAsync(courseId, userId, role);
        if (lessons is null)
            return StatusCode(403, new ApiErrorResponse("Bạn không có quyền truy cập khóa học này."));

        return Ok(lessons);
    }
}
