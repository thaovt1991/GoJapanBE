using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>Bài luyện nghe trong khóa học (tab "Luyện nghe" của trang học).</summary>
public class ListeningExercise
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Mã khóa học nghiệp vụ (Course.CourseId), không phải Mongo _id.</summary>
    public string CourseId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>URL file audio / video (Cloudinary hoặc link ngoài). Giữ tên AudioUrl để tương thích dữ liệu cũ.</summary>
    public string AudioUrl { get; set; } = string.Empty;

    /// <summary>audio | video — xem <see cref="Constants.ListeningMediaTypes"/>. Bài cũ không có trường → audio.</summary>
    public string MediaType { get; set; } = Constants.ListeningMediaTypes.Audio;

    /// <summary>Lời thoại tiếng Nhật (học viên bật/tắt khi nghe).</summary>
    public string Transcript { get; set; } = string.Empty;

    /// <summary>Bản dịch tiếng Việt của lời thoại.</summary>
    public string Translation { get; set; } = string.Empty;

    /// <summary>
    /// Ảnh minh họa của bài (theo thứ tự hiển thị). Ảnh tải lên nằm ở folder Cloudinary "lesson-content/",
    /// được <see cref="Services.LessonContentImageCleanupService"/> coi là đang dùng. Bài cũ không có trường → rỗng.
    /// </summary>
    public List<string> ImageUrls { get; set; } = [];

    public int Order { get; set; }

    public bool IsPublished { get; set; }

    /// <summary>Thời gian làm bài tập (phút), 0 = không giới hạn. Bài cũ không có trường → 0.</summary>
    public int TimeLimitMinutes { get; set; }

    /// <summary>Câu hỏi bài tập (có thể rỗng). Học viên chỉ xem đáp án sau khi nộp bài.</summary>
    public List<ListeningQuestion> Questions { get; set; } = [];

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class ListeningQuestion
{
    public string QuestionId { get; set; } = Guid.NewGuid().ToString();

    public string Content { get; set; } = string.Empty;

    public List<QuizOption> Options { get; set; } = [];

    public string CorrectOptionId { get; set; } = string.Empty;

    /// <summary>Giải thích đáp án (hiện sau khi học viên nộp bài).</summary>
    public string Explanation { get; set; } = string.Empty;
}
