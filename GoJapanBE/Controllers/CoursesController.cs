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
    private readonly ICourseFileService _courseFileService;

    public CoursesController(
        ICourseService courseService,
        IUserService userService,
        ICourseFileService courseFileService)
    {
        _courseService = courseService;
        _userService = userService;
        _courseFileService = courseFileService;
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
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value;
        var courses = await _courseService.GetAllCoursesAsync(userId, role);
        return Ok(courses);
    }

    [HttpPost("enroll")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Enroll([FromBody] EnrollRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error) = await _userService.EnrollCourseAsync(userId, request.CourseId);
        if (!success)
            return BadRequest(new ApiErrorResponse(error ?? "Không thể đăng ký khóa học."));

        return Ok(new { message = "Đăng ký khóa học thành công." });
    }

    /// <summary>PATCH /api/courses/{courseId}/visibility — Admin ẩn/hiện khóa học.</summary>
    [HttpPatch("{courseId}/visibility")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> SetVisibility(string courseId, [FromBody] SetCourseVisibilityRequest request)
    {
        var (success, error, response) = await _courseService.SetCourseVisibilityAsync(courseId, request.IsHidden);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(response);
    }

    /// <summary>
    /// Chi tiết khóa học — Admin xem mọi khóa; Student chỉ xem khóa đã đăng ký.
    /// </summary>
    [HttpGet("{courseId}")]
    [Authorize]
    public async Task<IActionResult> GetCourseDetail(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        if (!await _courseService.CanAccessCourseAsync(courseId, userId, role))
            return StatusCode(403, new ApiErrorResponse("Bạn không có quyền truy cập khóa học này."));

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

    [HttpDelete("{courseId}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DeleteCourse(string courseId)
    {
        var (success, error) = await _courseService.DeleteCourseAsync(courseId);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã xóa khóa học." });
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

    /// <summary>
    /// GET /api/courses/{courseId}/shared-files
    /// Học viên đã đăng ký — xem danh sách file được Admin chia sẻ.
    /// </summary>
    [HttpGet("{courseId}/shared-files")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> GetSharedFiles(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var (success, error, files) = await _courseFileService.GetSharedFilesForStudentAsync(courseId, userId);
        if (!success)
            return StatusCode(403, new ApiErrorResponse(error!));

        return Ok(files);
    }

    /// <summary>Xem trực tiếp file được share (inline).</summary>
    [HttpGet("{courseId}/shared-files/{fileId}/view")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> ViewSharedFile(string courseId, string fileId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var result = await _courseFileService.OpenStudentSharedFileStreamAsync(courseId, fileId, userId);
        if (result is null)
            return StatusCode(403, new ApiErrorResponse("File không tồn tại hoặc bạn không có quyền truy cập."));

        var (stream, contentType, fileName) = result.Value;
        FileResponseHeaders.SetInline(Response, fileName);
        return File(stream!, contentType);
    }

    /// <summary>Tải xuống file được share (attachment).</summary>
    [HttpGet("{courseId}/shared-files/{fileId}/download")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> DownloadSharedFile(string courseId, string fileId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        var result = await _courseFileService.OpenStudentSharedFileStreamAsync(courseId, fileId, userId);
        if (result is null)
            return StatusCode(403, new ApiErrorResponse("File không tồn tại hoặc bạn không có quyền truy cập."));

        var (stream, contentType, fileName) = result.Value;
        return File(stream!, contentType, fileName);
    }

    // ── File đính kèm bài học: Admin hoặc học viên đã đăng ký ──

    /// <summary>GET /api/courses/{courseId}/lessons/{lessonId}/files</summary>
    [HttpGet("{courseId}/lessons/{lessonId}/files")]
    [Authorize]
    public async Task<IActionResult> GetLessonFiles(string courseId, string lessonId)
    {
        if (!await CanAccessAsync(courseId))
            return StatusCode(403, new ApiErrorResponse("Bạn không có quyền truy cập khóa học này."));

        return Ok(await _courseFileService.GetLessonFilesAsync(courseId, lessonId));
    }

    /// <summary>Xem trực tiếp file đính kèm bài học (inline).</summary>
    [HttpGet("{courseId}/lessons/{lessonId}/files/{fileId}/view")]
    [Authorize]
    public async Task<IActionResult> ViewLessonFile(string courseId, string lessonId, string fileId)
    {
        if (!await CanAccessAsync(courseId))
            return StatusCode(403, new ApiErrorResponse("Bạn không có quyền truy cập khóa học này."));

        var result = await _courseFileService.OpenLessonFileStreamAsync(courseId, lessonId, fileId);
        if (result is null)
            return NotFound(new ApiErrorResponse("Không thể mở file."));

        var (stream, contentType, fileName) = result.Value;
        FileResponseHeaders.SetInline(Response, fileName);
        return File(stream!, contentType);
    }

    /// <summary>Tải xuống file đính kèm bài học (attachment).</summary>
    [HttpGet("{courseId}/lessons/{lessonId}/files/{fileId}/download")]
    [Authorize]
    public async Task<IActionResult> DownloadLessonFile(string courseId, string lessonId, string fileId)
    {
        if (!await CanAccessAsync(courseId))
            return StatusCode(403, new ApiErrorResponse("Bạn không có quyền truy cập khóa học này."));

        var result = await _courseFileService.OpenLessonFileStreamAsync(courseId, lessonId, fileId);
        if (result is null)
            return NotFound(new ApiErrorResponse("Không thể tải file."));

        var (stream, contentType, fileName) = result.Value;
        return File(stream!, contentType, fileName);
    }

    private async Task<bool> CanAccessAsync(string courseId)
    {
        var userId = User.FindFirst("UserId")?.Value ?? string.Empty;
        var role = User.FindFirst("Role")?.Value ?? string.Empty;
        return await _courseService.CanAccessCourseAsync(courseId, userId, role);
    }
}
