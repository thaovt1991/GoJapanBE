using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>
/// Quản lý bài viết Kiến thức về Nhật Bản — chỉ Admin.
/// Route: /api/admin/knowledge
/// </summary>
[ApiController]
[Route("api/admin/knowledge")]
[Authorize(Roles = Roles.Admin)]
public class AdminKnowledgeController : ControllerBase
{
    private readonly IKnowledgeService _knowledgeService;

    public AdminKnowledgeController(IKnowledgeService knowledgeService)
    {
        _knowledgeService = knowledgeService;
    }

    /// <summary>POST — Tạo bài viết.</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveKnowledgePostRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value ?? string.Empty;
        var username = User.FindFirst("Username")?.Value ?? "admin";
        var (success, error, post) = await _knowledgeService.CreatePostAsync(request, userId, username);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));
        return Ok(post);
    }

    /// <summary>PUT — Cập nhật bài viết.</summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, [FromBody] SaveKnowledgePostRequest request)
    {
        var (success, error, post) = await _knowledgeService.UpdatePostAsync(id, request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));
        return Ok(post);
    }

    /// <summary>DELETE — Xóa bài viết kèm media và bình luận.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        var (success, error) = await _knowledgeService.DeletePostAsync(id);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));
        return Ok(new { message = "Đã xóa bài viết." });
    }

    /// <summary>POST — Upload ảnh/video lên Cloudinary (folder knowledge/).</summary>
    [HttpPost("media")]
    [RequestSizeLimit(104_857_600)] // 100 MB
    [RequestFormLimits(MultipartBodyLengthLimit = 104_857_600)]
    public async Task<IActionResult> UploadMedia(IFormFile file)
    {
        var (success, error, media) = await _knowledgeService.UploadMediaAsync(file);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));
        return Ok(media);
    }

    /// <summary>DELETE — Xóa media vừa upload nhưng chưa gắn vào bài (khi hủy/gỡ trong form).</summary>
    [HttpDelete("media")]
    public async Task<IActionResult> DeleteMedia([FromQuery] string publicId, [FromQuery] string type = "image")
    {
        var (success, error) = await _knowledgeService.DeleteUploadedMediaAsync(publicId, type);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));
        return Ok(new { message = "Đã xóa media." });
    }
}
