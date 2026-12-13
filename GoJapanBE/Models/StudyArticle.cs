using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>
/// Bài đọc hiểu / bài ngữ pháp của khóa học (tab "Đọc hiểu", "Ngữ pháp" trong trang học).
/// Hai loại cùng cấu trúc, lưu ở hai collection riêng: ReadingLessons, GrammarLessons.
/// </summary>
public class StudyArticle
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Mã khóa học nghiệp vụ (Course.CourseId), không phải Mongo _id.</summary>
    public string CourseId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Nội dung HTML từ trình soạn thảo (giống nội dung bài học). Ảnh chèn vào nằm ở folder Cloudinary "lesson-content/",
    /// được <see cref="Services.LessonContentImageCleanupService"/> coi là đang dùng.
    /// </summary>
    public string Content { get; set; } = string.Empty;

    public int Order { get; set; }

    public bool IsPublished { get; set; }

    /// <summary>Câu hỏi trắc nghiệm tự luyện (có thể rỗng) — cùng cấu trúc câu hỏi luyện nghe.</summary>
    public List<ListeningQuestion> Questions { get; set; } = [];

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
