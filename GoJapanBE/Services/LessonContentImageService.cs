using System.Text.RegularExpressions;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GoJapanBE.DTOs;

namespace GoJapanBE.Services;

public interface ILessonContentImageService
{
    Task<(bool Success, string? Error, LessonContentImageDto? Image)> UploadAsync(IFormFile file);
}

/// <summary>
/// Upload ảnh chèn vào nội dung văn bản bài học (dán Ctrl+V / chọn ảnh trong textarea).
/// Ảnh lưu ở folder Cloudinary "lesson-content/" — không theo courseId vì lúc tạo khóa học chưa có Id.
/// Ảnh không còn bài học nào dùng được <see cref="LessonContentImageCleanupService"/> dọn định kỳ.
/// </summary>
public class LessonContentImageService : ILessonContentImageService
{
    /// <summary>Folder Cloudinary chứa ảnh nội dung bài học — dùng chung với job dọn file mồ côi.</summary>
    public const string CloudinaryFolder = "lesson-content";

    /// <summary>Giới hạn dung lượng một ảnh: 10 MB.</summary>
    public const long MaxFileSize = 10 * 1024 * 1024;

    /// <summary>Bắt publicId "lesson-content/{guid}" trong URL ảnh nằm trong nội dung bài học.</summary>
    public static readonly Regex PublicIdInContentRegex = new(
        $@"/{CloudinaryFolder}/([a-f0-9]{{32}})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// PublicId "lesson-content/{guid}" (chữ thường) nếu URL là ảnh do hệ thống tải lên Cloudinary; link ngoài → null.
    /// </summary>
    public static string? PublicIdFromUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || !uri.Host.EndsWith("cloudinary.com", StringComparison.OrdinalIgnoreCase))
            return null;
        var match = PublicIdInContentRegex.Match(uri.AbsolutePath);
        return match.Success ? $"{CloudinaryFolder}/{match.Groups[1].Value.ToLowerInvariant()}" : null;
    }

    private static readonly HashSet<string> ImageExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp"];

    private static readonly Dictionary<string, string> ContentTypeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/gif"] = ".gif",
        ["image/webp"] = ".webp",
        ["image/bmp"] = ".bmp"
    };

    private readonly Cloudinary _cloudinary;

    public LessonContentImageService(Cloudinary cloudinary)
    {
        _cloudinary = cloudinary;
    }

    public async Task<(bool Success, string? Error, LessonContentImageDto? Image)> UploadAsync(IFormFile file)
    {
        if (file is null || file.Length == 0)
            return (false, "File không hợp lệ hoặc rỗng.", null);
        if (file.Length > MaxFileSize)
            return (false, "Ảnh vượt quá 10 MB.", null);

        // Ảnh dán từ clipboard có thể không có tên / đuôi → suy ra từ Content-Type
        var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
        if (!ImageExtensions.Contains(ext))
        {
            if (!ContentTypeExtensions.TryGetValue(file.ContentType ?? string.Empty, out var mapped))
                return (false, "Chỉ hỗ trợ ảnh (jpg, png, gif, webp, bmp).", null);
            ext = mapped;
        }

        var fileName = string.IsNullOrWhiteSpace(file.FileName) || !Path.HasExtension(file.FileName)
            ? $"pasted{ext}"
            : file.FileName;

        await using var stream = file.OpenReadStream();
        var result = await _cloudinary.UploadAsync(new ImageUploadParams
        {
            File = new FileDescription(fileName, stream),
            Folder = CloudinaryFolder,
            PublicId = Guid.NewGuid().ToString("N"),
            Overwrite = false
        });

        if (result.Error is not null)
            return (false, $"Upload Cloudinary thất bại: {result.Error.Message}", null);

        return (true, null, new LessonContentImageDto(result.SecureUrl.ToString(), result.PublicId, fileName));
    }
}
