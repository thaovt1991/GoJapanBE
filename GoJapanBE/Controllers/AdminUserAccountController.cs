using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>
/// API xóa mềm / khôi phục / xóa vĩnh viễn tài khoản học viên — chỉ Admin.
/// Route prefix: /api/admin/users
/// Tài khoản xóa mềm được giữ <see cref="AdminUserService.SoftDeleteRetentionDays"/> ngày,
/// sau đó job <see cref="DeletedStudentPurgeService"/> tự xóa vĩnh viễn.
/// </summary>
[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = Roles.Admin)]
public class AdminUserAccountController : ControllerBase
{
    private readonly IAdminUserService _adminUserService;

    public AdminUserAccountController(IAdminUserService adminUserService)
    {
        _adminUserService = adminUserService;
    }

    /// <summary>
    /// DELETE /api/admin/users/{id}
    /// Xóa mềm: chuyển tài khoản vào danh sách "Đã xóa", học viên không đăng nhập được.
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> SoftDelete(string id)
    {
        var (success, error) = await _adminUserService.SoftDeleteAsync(id);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new
        {
            message = $"Đã chuyển tài khoản vào danh sách đã xóa. Có thể khôi phục trong {AdminUserService.SoftDeleteRetentionDays} ngày."
        });
    }

    /// <summary>
    /// GET /api/admin/users/deleted
    /// Danh sách tài khoản đã xóa mềm (phân trang, tìm kiếm), sắp xếp theo ngày xóa cũ nhất trước.
    /// </summary>
    [HttpGet("deleted")]
    public async Task<IActionResult> GetDeleted(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? searchTerm = null)
    {
        var result = await _adminUserService.GetDeletedStudentsAsync(
            new DeletedStudentListQuery(pageNumber, pageSize, searchTerm));
        return Ok(result);
    }

    /// <summary>
    /// PATCH /api/admin/users/{id}/restore
    /// Khôi phục tài khoản đã xóa mềm.
    /// </summary>
    [HttpPatch("{id}/restore")]
    public async Task<IActionResult> Restore(string id)
    {
        var (success, error) = await _adminUserService.RestoreAsync(id);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã khôi phục tài khoản." });
    }

    /// <summary>
    /// DELETE /api/admin/users/{id}/permanent
    /// Xóa vĩnh viễn tài khoản (chỉ tài khoản đã xóa mềm) kèm toàn bộ dữ liệu liên quan.
    /// </summary>
    [HttpDelete("{id}/permanent")]
    public async Task<IActionResult> PermanentDelete(string id)
    {
        var (success, error) = await _adminUserService.PermanentDeleteAsync(id);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đã xóa vĩnh viễn tài khoản." });
    }
}
