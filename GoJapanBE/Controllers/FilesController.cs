using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>Truy cập file được chia sẻ công khai qua ShareToken.</summary>
[ApiController]
[Route("api/files")]
public class FilesController : ControllerBase
{
    private readonly ICourseFileService _courseFileService;

    public FilesController(ICourseFileService courseFileService)
    {
        _courseFileService = courseFileService;
    }

    [HttpGet("share/{shareToken}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetSharedFile(string shareToken)
    {
        var file = await _courseFileService.GetSharedFileAsync(shareToken);
        if (file is null)
            return NotFound(new ApiErrorResponse("File không tồn tại hoặc chưa được chia sẻ."));

        return Ok(file);
    }

    /// <summary>Stream file chia sẻ để xem trực tiếp trong trình duyệt.</summary>
    [HttpGet("share/{shareToken}/view")]
    [AllowAnonymous]
    public async Task<IActionResult> ViewSharedFile(string shareToken)
    {
        var result = await _courseFileService.OpenSharedFileStreamAsync(shareToken);
        if (result is null)
            return NotFound(new ApiErrorResponse("Không thể mở file."));

        var (stream, contentType, fileName) = result.Value;
        Response.Headers.ContentDisposition = $"inline; filename=\"{fileName}\"";
        return File(stream!, contentType);
    }
}
