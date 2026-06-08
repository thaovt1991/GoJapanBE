using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>
/// Đơn đăng ký khóa học — collection "CourseRegistrations".
/// Học viên gửi đơn → Admin duyệt → mới được thêm vào EnrolledCourseIds.
/// </summary>
public class CourseRegistration
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    public string UserFullName { get; set; } = string.Empty;

    public string CourseId { get; set; } = string.Empty;

    public string CourseName { get; set; } = string.Empty;

    public decimal Price { get; set; }

    /// <summary>Pending | Approved | Rejected</summary>
    public string Status { get; set; } = Constants.RegistrationStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ApprovedAt { get; set; }
}
