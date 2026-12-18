using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>
/// Một lượt làm bài tập của học viên (luyện nghe / đọc hiểu / ngữ pháp / bài tập Kanji).
/// Tạo khi học viên bấm "Bắt đầu làm bài tập"; SubmittedAt = null nghĩa là đang làm.
/// Giáo viên xem và đánh giá (điểm, nhận xét) sau khi học viên nộp.
/// </summary>
public class PracticeSubmission
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string CourseId { get; set; } = string.Empty;

    /// <summary>listening | reading | grammar | kanji-exercise — xem <see cref="Constants.PracticeKinds"/>.</summary>
    public string Kind { get; set; } = string.Empty;

    public string ExerciseId { get; set; } = string.Empty;

    /// <summary>Tiêu đề bài lúc làm (giữ lại khi bài bị đổi tên / xóa).</summary>
    public string ExerciseTitle { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Thời gian làm bài lúc bắt đầu, 0 = không giới hạn.</summary>
    public int TimeLimitMinutes { get; set; }

    public DateTime? SubmittedAt { get; set; }

    /// <summary>Nộp do hết giờ (tự động) chứ không phải học viên bấm "Nộp bài".</summary>
    public bool AutoSubmitted { get; set; }

    public List<PracticeAnswer> Answers { get; set; } = [];

    public int CorrectCount { get; set; }

    public int TotalQuestions { get; set; }

    /// <summary>Điểm tự chấm thang 10 (làm tròn 1 chữ số).</summary>
    public double AutoScore { get; set; }

    /// <summary>Điểm giáo viên chấm lại (null = giữ điểm tự chấm).</summary>
    public double? TeacherScore { get; set; }

    public string TeacherComment { get; set; } = string.Empty;

    public DateTime? ReviewedAt { get; set; }

    public string? ReviewedByName { get; set; }
}

public class PracticeAnswer
{
    public string QuestionId { get; set; } = string.Empty;

    /// <summary>Rỗng = bỏ trống.</summary>
    public string SelectedOptionId { get; set; } = string.Empty;

    public bool IsCorrect { get; set; }
}
