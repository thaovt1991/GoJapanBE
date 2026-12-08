using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>
/// API quản trị học viên — chỉ Admin được truy cập.
/// Route prefix: /api/admin/students
/// </summary>
[ApiController]
[Route("api/admin/students")]
[Authorize(Roles = Roles.Admin)]
public class AdminUserController : ControllerBase
{
    private readonly IAdminUserService _adminUserService;
    private readonly IQuizService _quizService;
    private readonly IRsaService _rsaService;

    public AdminUserController(IAdminUserService adminUserService, IQuizService quizService, IRsaService rsaService)
    {
        _adminUserService = adminUserService;
        _quizService = quizService;
        _rsaService = rsaService;
    }

    /// <summary>
    /// GET /api/admin/students
    /// Danh sách học viên có phân trang, tìm kiếm và lọc trạng thái.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetStudents(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? searchTerm = null,
        [FromQuery] bool? isVerified = null,
        [FromQuery] bool? isOnline = null)
    {
        var query = new StudentListQuery(pageNumber, pageSize, searchTerm, isVerified, isOnline);
        var result = await _adminUserService.GetStudentsAsync(query);
        return Ok(result);
    }

    /// <summary>
    /// GET /api/admin/students/{id}
    /// Chi tiết học viên kèm danh sách khóa học đã đăng ký (Aggregation $lookup).
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetStudentDetail(string id)
    {
        var detail = await _adminUserService.GetStudentDetailAsync(id);
        if (detail is null)
            return NotFound(new ApiErrorResponse("Không tìm thấy học viên."));

        return Ok(detail);
    }

    /// <summary>
    /// PUT /api/admin/students/{id}
    /// Cập nhật thông tin cơ bản của học viên.
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateStudent(string id, [FromBody] UpdateStudentRequest request)
    {
        var (success, error) = await _adminUserService.UpdateStudentAsync(id, request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Cập nhật thông tin học viên thành công." });
    }

    /// <summary>
    /// PATCH /api/admin/students/{id}/toggle-status
    /// Khóa / mở khóa tài khoản hoặc kích hoạt thủ công (verify).
    /// Body: { "action": "lock" | "unlock" | "verify" }
    /// </summary>
    [HttpPatch("{id}/toggle-status")]
    public async Task<IActionResult> ToggleStatus(string id, [FromBody] ToggleStudentStatusRequest request)
    {
        var (success, error) = await _adminUserService.ToggleStatusAsync(id, request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Cập nhật trạng thái tài khoản thành công." });
    }

    /// <summary>
    /// PATCH /api/admin/students/{id}/reset-password
    /// Admin đặt lại mật khẩu cho học viên. Body: { "newPassword": "<RSA encrypted>" }
    /// </summary>
    [HttpPatch("{id}/reset-password")]
    public async Task<IActionResult> ResetPassword(string id, [FromBody] ResetStudentPasswordRequest request)
    {
        string newPassword;
        try
        {
            newPassword = _rsaService.Decrypt(request.NewPassword);
        }
        catch
        {
            return BadRequest(new ApiErrorResponse("Không thể giải mã mật khẩu."));
        }

        var (success, error) = await _adminUserService.ResetPasswordAsync(id, newPassword);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đặt lại mật khẩu thành công." });
    }

    /// <summary>
    /// POST /api/admin/students/{id}/assign-course
    /// Admin gán thêm khóa học cho học viên ($addToSet EnrolledCourseIds).
    /// </summary>
    [HttpPost("{id}/assign-course")]
    public async Task<IActionResult> AssignCourse(string id, [FromBody] AssignCourseRequest request)
    {
        var (success, error) = await _adminUserService.AssignCourseAsync(id, request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Gán khóa học thành công." });
    }

    /// <summary>GET /api/admin/students/{id}/quiz-history — lịch sử bài kiểm tra đã nộp.</summary>
    [HttpGet("{id}/quiz-history")]
    public async Task<IActionResult> GetQuizHistory(string id)
    {
        var detail = await _adminUserService.GetStudentDetailAsync(id);
        if (detail is null)
            return NotFound(new ApiErrorResponse("Không tìm thấy học viên."));

        var items = await _quizService.GetAdminStudentHistoryAsync(id);
        return Ok(items);
    }
}
