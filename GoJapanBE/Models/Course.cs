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

    /// <summary>Giá gốc.</summary>
    public decimal Price { get; set; }

    /// <summary>Giá khuyến mãi (null = không giảm giá). Hợp lệ khi 0 ≤ SalePrice &lt; Price.</summary>
    public decimal? SalePrice { get; set; }

    /// <summary>Giá học viên thực trả: giá khuyến mãi nếu hợp lệ, ngược lại là giá gốc.</summary>
    public decimal EffectivePrice =>
        SalePrice is { } sale && sale >= 0 && sale < Price ? sale : Price;

    /// <summary>Ẩn khỏi danh sách công khai — học viên chưa đăng ký không thấy/không đăng ký được.</summary>
    public bool IsHidden { get; set; }

    /// <summary>
    /// Ảnh đại diện khóa học dạng data URL base64 (vd: "data:image/jpeg;base64,...").
    /// Chuỗi rỗng = chưa có ảnh.
    /// </summary>
    public string ImageBase64 { get; set; } = string.Empty;

    public List<Lesson> Lessons { get; set; } = [];
}
