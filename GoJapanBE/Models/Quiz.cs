using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

public class Quiz
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Mã khóa học nghiệp vụ (Course.CourseId), không phải Mongo _id.</summary>
    public string CourseId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>MultipleChoice | Listening | ReadingWriting</summary>
    public string QuizType { get; set; } = Constants.QuizTypes.MultipleChoice;

    /// <summary>Thời gian làm bài (phút). 0 = không giới hạn.</summary>
    public int TimeLimitMinutes { get; set; }

    /// <summary>Điểm đạt tối thiểu (%).</summary>
    public int PassingScorePercent { get; set; } = 60;

    public int Order { get; set; }

    public bool IsPublished { get; set; }

    public List<QuizQuestion> Questions { get; set; } = [];

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class QuizQuestion
{
    public string QuestionId { get; set; } = Guid.NewGuid().ToString();

    public string Content { get; set; } = string.Empty;

    /// <summary>URL audio/video nghe (Listening).</summary>
    public string? AudioUrl { get; set; }

    /// <summary>Đoạn văn đọc hiểu (ReadingWriting).</summary>
    public string? Passage { get; set; }

    /// <summary>
    /// Ảnh minh họa của câu (câu Nghe, vd "nhìn tranh chọn đáp án"), theo thứ tự hiển thị.
    /// Ảnh tải lên nằm ở folder Cloudinary "lesson-content/". Câu cũ không có trường → rỗng.
    /// </summary>
    public List<string> ImageUrls { get; set; } = [];

    /// <summary>true = câu trả lời viết (chấm theo CorrectTextAnswer).</summary>
    public bool IsWriting { get; set; }

    public List<QuizOption> Options { get; set; } = [];

    /// <summary>OptionId đáp án đúng (trắc nghiệm / nghe).</summary>
    public string? CorrectOptionId { get; set; }

    /// <summary>Đáp án chữ (đọc viết) — so khớp không phân biệt hoa thường, trim.</summary>
    public string? CorrectTextAnswer { get; set; }

    public int Points { get; set; } = 1;

    public int Order { get; set; }
}

public class QuizOption
{
    public string OptionId { get; set; } = Guid.NewGuid().ToString();

    public string Text { get; set; } = string.Empty;
}
