using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GoJapanBE.Controllers;

/// <summary>
/// Quản lý file tài liệu theo folder khóa học trên Cloudinary — chỉ Admin.
/// Route: /api/admin/courses/{courseId}/files
/// </summary>
[ApiController]
[Route("api/admin/courses/{courseId}/files")]
[Authorize(Roles = Roles.Admin)]
public class AdminCourseFileController : ControllerBase
{
    private readonly ICourseFileService _courseFileService;

    public AdminCourseFileController(ICourseFileService courseFileService)
    {
        _courseFileService = courseFileService;
    }

    /// <summary>GET — Danh sách file trong folder khóa học.</summary>
    [HttpGet]
    public async Task<IActionResult> GetFiles(string courseId)
    {
        var files = await _courseFileService.GetFilesByCourseAsync(courseId);
        return Ok(files);
    }

    /// <summary>GET — Chi tiết một file.</summary>
    [HttpGet("{fileId}")]
    public async Task<IActionResult> GetFile(string courseId, string fileId)
    {
        var file = await _courseFileService.GetFileByIdAsync(courseId, fileId);
        if (file is null)
            return NotFound(new ApiErrorResponse("Không tìm thấy file."));

        return Ok(file);
    }

    /// <summary>POST — Upload file vào folder Cloudinary courses/{courseId}.</summary>
    [HttpPost]
    [RequestSizeLimit(104_857_600)] // 100 MB — đủ cho video bài học
    [RequestFormLimits(MultipartBodyLengthLimit = 104_857_600)]
    public async Task<IActionResult> UploadFile(
        string courseId,
        IFormFile file,
        [FromForm] string? objectId = null,
        [FromForm] string? objectType = null)
    {
        var username = User.FindFirst("Username")?.Value ?? "admin";
        var (success, error, uploaded) = await _courseFileService.UploadAsync(
            courseId, file, username, objectId, objectType);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(uploaded);
    }

    /// <summary>PATCH — Bật/tắt chia sẻ file (sinh link share).</summary>
    [HttpPatch("{fileId}/share")]
    public async Task<IActionResult> ToggleShare(
        string courseId,
        string fileId,
        [FromBody] ToggleFileShareRequest request)
    {
        var (success, error, file) = await _courseFileService.ToggleShareAsync(courseId, fileId, request.Enable);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(file);
    }

    /// <summary>GET — Stream file để xem trực tiếp (inline) qua backend proxy.</summary>
    [HttpGet("{fileId}/view")]
    public async Task<IActionResult> ViewFile(string courseId, string fileId)
    {
        var result = await _courseFileService.OpenFileStreamAsync(courseId, fileId);
        if (result is null)
            return NotFound(new ApiErrorResponse("Không thể mở file."));

        var (stream, contentType, fileName) = result.Value;
        FileResponseHeaders.SetInline(Response, fileName);
        return File(stream!, contentType);
    }

    /// <summary>DELETE — Xóa file trên Cloudinary và MongoDB.</summary>
    [HttpDelete("{fileId}")]
    public async Task<IActionResult> DeleteFile(string courseId, string fileId)
    {
        var (success, error) = await _courseFileService.DeleteAsync(courseId, fileId);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Xóa file thành công." });
    }
}
