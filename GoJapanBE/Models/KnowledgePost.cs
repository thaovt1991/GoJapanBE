using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>
/// Bài viết "Kiến thức về Nhật Bản" — Admin đăng, mọi người xem, học viên bình luận.
/// Media lưu trên Cloudinary folder knowledge/ hoặc là link YouTube.
/// </summary>
public class KnowledgePost
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    /// <summary>Nội dung dạng văn bản thuần (giữ xuống dòng).</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>URL ảnh bìa (thường là ảnh đầu tiên trong Media).</summary>
    public string? CoverImageUrl { get; set; }

    public List<KnowledgeMedia> Media { get; set; } = [];

    public string AuthorId { get; set; } = string.Empty;

    public string AuthorName { get; set; } = string.Empty;

    public int CommentCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Một ảnh / video gắn với bài viết.</summary>
public class KnowledgeMedia
{
    /// <summary>image | video | youtube</summary>
    public string Type { get; set; } = "image";

    public string Url { get; set; } = string.Empty;

    /// <summary>Public ID trên Cloudinary — rỗng với link YouTube.</summary>
    public string? PublicId { get; set; }

    public string? FileName { get; set; }
}
