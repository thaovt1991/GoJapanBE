using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>
/// Kiến thức về Nhật Bản — xem bài (công khai) và bình luận (cần đăng nhập).
/// Route: /api/knowledge
/// </summary>
[ApiController]
[Route("api/knowledge")]
public class KnowledgeController : ControllerBase
{
    private readonly IKnowledgeService _knowledgeService;

    public KnowledgeController(IKnowledgeService knowledgeService)
    {
        _knowledgeService = knowledgeService;
    }

    /// <summary>GET — Danh sách bài viết (phân trang, tìm kiếm).</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetPosts(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12)
    {
        return Ok(await _knowledgeService.GetPostsAsync(search, page, pageSize));
    }

    /// <summary>GET — Chi tiết bài viết.</summary>
    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPost(string id)
    {
        var post = await _knowledgeService.GetPostAsync(id);
        if (post is null)
            return NotFound(new ApiErrorResponse("Không tìm thấy bài viết."));
        return Ok(post);
    }

    /// <summary>GET — Danh sách bình luận của bài.</summary>
    [HttpGet("{id}/comments")]
    [AllowAnonymous]
    public async Task<IActionResult> GetComments(string id)
    {
        var comments = await _knowledgeService.GetCommentsAsync(id);
        if (comments is null)
            return NotFound(new ApiErrorResponse("Không tìm thấy bài viết."));
        return Ok(comments);
    }

    /// <summary>POST — Thêm bình luận.</summary>
    [HttpPost("{id}/comments")]
    [Authorize]
    public async Task<IActionResult> AddComment(string id, [FromBody] CreateKnowledgeCommentRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Phiên đăng nhập không hợp lệ."));

        var role = User.FindFirst("Role")?.Value ?? Roles.Student;
        var (success, error, comment) = await _knowledgeService.AddCommentAsync(id, userId, role, request.Content);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));
        return Ok(comment);
    }

    /// <summary>DELETE — Xóa bình luận (chủ bình luận hoặc Admin).</summary>
    [HttpDelete("{id}/comments/{commentId}")]
    [Authorize]
    public async Task<IActionResult> DeleteComment(string id, string commentId)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Phiên đăng nhập không hợp lệ."));

        var isAdmin = User.FindFirst("Role")?.Value == Roles.Admin;
        var (success, error, status) = await _knowledgeService.DeleteCommentAsync(id, commentId, userId, isAdmin);
        if (!success)
            return StatusCode(status, new ApiErrorResponse(error!));
        return Ok(new { message = "Đã xóa bình luận." });
    }
}
