using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

public class Course
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Mã khóa học do Admin nhập — duy nhất trong hệ thống.
    /// Học viên đăng ký lưu mã này vào EnrolledCourseIds (không dùng MongoDB _id).
    /// </summary>
    public string CourseId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Lecturer { get; set; } = string.Empty;

    public string Duration { get; set; } = string.Empty;

    public decimal Price { get; set; }

    /// <summary>Ẩn khỏi danh sách công khai — học viên chưa đăng ký không thấy/không đăng ký được.</summary>
    public bool IsHidden { get; set; }

    public List<Lesson> Lessons { get; set; } = [];
}
