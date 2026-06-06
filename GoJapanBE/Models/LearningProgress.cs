using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>
/// Tiến độ học tập của học viên theo từng khóa học — collection "LearningProgresses".
/// Tách riêng khỏi User document để tránh phình to dữ liệu động.
/// </summary>
public class LearningProgress
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    /// <summary>ID học viên (MongoDB ObjectId dạng string).</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>Mã khóa học (Course.CourseId).</summary>
    public string CourseId { get; set; } = string.Empty;

    /// <summary>ID bài học đang học dở — bookmark khi quay lại.</summary>
    public string CurrentLessonId { get; set; } = string.Empty;

    /// <summary>Danh sách LessonId đã bấm "Hoàn thành".</summary>
    public List<string> CompletedLessonIds { get; set; } = [];

    /// <summary>Phần trăm tiến độ: (Completed / Tổng bài) * 100.</summary>
    public int ProgressPercentage { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
