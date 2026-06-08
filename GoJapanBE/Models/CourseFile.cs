using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>
/// Metadata file tài liệu khóa học — file thực tế lưu trên Cloudinary theo folder courses/{CourseId}.
/// </summary>
public class CourseFile
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Mã khóa học (Course.CourseId) — tương ứng folder trên Cloudinary.</summary>
    public string CourseId { get; set; } = string.Empty;

    /// <summary>ID đối tượng sở hữu file (CourseId, LessonId, ...).</summary>
    public string ObjectId { get; set; } = string.Empty;

    /// <summary>Kiểu đối tượng — xem <see cref="Constants.FileObjectTypes"/>.</summary>
    public string ObjectType { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    /// <summary>Public ID trên Cloudinary — dùng khi xóa file.</summary>
    public string CloudinaryPublicId { get; set; } = string.Empty;

    /// <summary>Loại resource Cloudinary: image | video | raw</summary>
    public string ResourceType { get; set; } = "raw";

    /// <summary>URL truy cập file trên Cloudinary.</summary>
    public string FileUrl { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    /// <summary>true = file được chia sẻ công khai qua ShareToken.</summary>
    public bool IsShared { get; set; }

    /// <summary>Token duy nhất dùng trong link chia sẻ công khai.</summary>
    public string? ShareToken { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public string UploadedBy { get; set; } = string.Empty;
}
