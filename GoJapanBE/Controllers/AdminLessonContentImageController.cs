using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

/// <summary>
/// Upload ảnh chèn vào nội dung văn bản bài học — chỉ Admin.
/// Route: /api/admin/courses/content-images
/// </summary>
[ApiController]
[Route("api/admin/courses/content-images")]
[Authorize(Roles = Roles.Admin)]
public class AdminLessonContentImageController : ControllerBase
{
    private readonly ILessonContentImageService _imageService;

    public AdminLessonContentImageController(ILessonContentImageService imageService)
    {
        _imageService = imageService;
    }

    /// <summary>POST — Upload một ảnh (tối đa 10 MB) lên Cloudinary folder lesson-content/.</summary>
    [HttpPost]
    [RequestSizeLimit(11_534_336)] // 11 MB (chừa phần header multipart)
    [RequestFormLimits(MultipartBodyLengthLimit = 11_534_336)]
    public async Task<IActionResult> Upload(IFormFile file)
    {
        var (success, error, image) = await _imageService.UploadAsync(file);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));
        return Ok(image);
    }
}
