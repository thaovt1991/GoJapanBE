namespace GoJapanBE.DTOs;

public record CourseFileDto(
    string Id,
    string CourseId,
    string ObjectId,
    string ObjectType,
    string FileName,
    string FileUrl,
    string ViewUrl,
    string ResourceType,
    string ContentType,
    long FileSizeBytes,
    bool IsShared,
    string? ShareToken,
    string? ShareUrl,
    DateTime UploadedAt,
    string UploadedBy);

public record ToggleFileShareRequest(bool Enable);

public record SharedFileResponse(
    string FileName,
    string FileUrl,
    string ViewUrl,
    string ResourceType,
    string ContentType,
    long FileSizeBytes,
    string CourseId);

/// <summary>File được chia sẻ — hiển thị cho học viên đã đăng ký khóa học.</summary>
public record StudentCourseFileDto(
    string Id,
    string CourseId,
    string ObjectId,
    string ObjectType,
    string FileName,
    string ResourceType,
    string ContentType,
    long FileSizeBytes,
    DateTime UploadedAt,
    /// <summary>URL Cloudinary công khai — chỉ có với file Office (Word/Excel/PowerPoint) để xem qua Office Online Viewer.</summary>
    string? OfficeFileUrl);

/// <summary>File đính kèm bài học — hiển thị cho học viên đã đăng ký và Admin.</summary>
public record LessonFileDto(
    string Id,
    string LessonId,
    string FileName,
    string ResourceType,
    string ContentType,
    long FileSizeBytes,
    DateTime UploadedAt,
    /// <summary>URL Cloudinary trực tiếp — chỉ có với ảnh/video để hiển thị inline.</summary>
    string? MediaUrl,
    /// <summary>URL Cloudinary công khai — chỉ có với file Office để xem qua Office Online Viewer.</summary>
    string? OfficeFileUrl);
