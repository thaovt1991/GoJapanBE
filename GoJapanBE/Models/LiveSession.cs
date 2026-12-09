using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>
/// Buổi học live theo lịch — collection "LiveSessions".
/// Admin tạo buổi học gắn với một khóa học; học viên đã được duyệt vào khóa tự đăng ký (không cần duyệt).
/// </summary>
public class LiveSession
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Mã khóa học (Course.CourseId) — không phải MongoDB _id.</summary>
    public string CourseId { get; set; } = string.Empty;

    /// <summary>Tên khóa học tại thời điểm tạo buổi (để hiển thị nhanh).</summary>
    public string CourseTitle { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Teacher { get; set; } = string.Empty;

    /// <summary>Thời điểm bắt đầu (UTC).</summary>
    public DateTime StartAt { get; set; }

    /// <summary>Thời điểm kết thúc (UTC).</summary>
    public DateTime EndAt { get; set; }

    /// <summary>Link phòng học (Zoom / Google Meet...). Chỉ trả cho học viên đã đăng ký.</summary>
    public string MeetingUrl { get; set; } = string.Empty;

    /// <summary>Số chỗ tối đa.</summary>
    public int Capacity { get; set; }

    /// <summary>Số học viên đã đăng ký — luôn cập nhật cùng lúc với Attendees.</summary>
    public int RegisteredCount { get; set; }

    public List<LiveSessionAttendee> Attendees { get; set; } = [];

    /// <summary>true = Admin đã hủy buổi học (giữ lại để học viên biết).</summary>
    public bool IsCancelled { get; set; }

    /// <summary>Mã chuỗi buổi học lặp lại (null = buổi đơn lẻ).</summary>
    public string? SeriesId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class LiveSessionAttendee
{
    public string UserId { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
}
