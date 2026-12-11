using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>
/// Thực thể User lưu trữ trong MongoDB collection "users".
/// MongoDB là schema-less: các trường mới sẽ tự động được thêm khi insert/update
/// mà không cần migration như SQL.
/// </summary>
public class User
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public DateTime DateOfBirth { get; set; }

    public string Gender { get; set; } = string.Empty;

    /// <summary>Số điện thoại dùng để nhận OTP qua SMS.</summary>
    public string PhoneNumber { get; set; } = string.Empty;

    /// <summary>Email dùng để nhận OTP qua thư điện tử.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// false = tài khoản mới đăng ký, chưa xác thực OTP.
    /// true  = đã verify OTP thành công, được phép đăng nhập.
    /// </summary>
    public bool IsVerified { get; set; }

    /// <summary>
    /// true = Admin đã khóa tài khoản, học viên không thể đăng nhập.
    /// false = tài khoản hoạt động bình thường.
    /// </summary>
    public bool IsLocked { get; set; }

    /// <summary>Mã OTP 6 chữ số tạm lưu trong DB để đối chiếu (xóa sau khi verify).</summary>
    public string VerificationOtp { get; set; } = string.Empty;

    /// <summary>
    /// Thời điểm OTP hết hạn, lưu dạng UTC trong MongoDB.
    /// DateTime trong .NET khi serialize sang MongoDB được lưu dạng BSON Date (ISODate).
    /// </summary>
    public DateTime? OtpExpiryTime { get; set; }

    public string Role { get; set; } = Constants.Roles.Student;

    /// <summary>Danh sách mã khóa học (CourseId) mà học viên đã đăng ký — không lưu MongoDB _id.</summary>
    public List<string> EnrolledCourseIds { get; set; } = [];

    /// <summary>Mã khóa học (CourseId) đang học — không phải MongoDB _id.</summary>
    public string? CurrentCourseId { get; set; }

    public int LoginCount { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public bool IsOnline { get; set; }

    /// <summary>URL ảnh đại diện trên Cloudinary (folder "avatars/"). null = chưa đặt ảnh → hiển thị chữ cái đầu.</summary>
    public string? AvatarUrl { get; set; }

    /// <summary>PublicId Cloudinary của ảnh đại diện — dùng để xóa ảnh cũ khi đổi / gỡ / xóa vĩnh viễn tài khoản.</summary>
    public string? AvatarPublicId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Thời điểm Admin xóa mềm tài khoản. null = đang hoạt động.
    /// Tài khoản đã xóa mềm không đăng nhập được, nằm trong danh sách "Đã xóa"
    /// và bị job <c>DeletedStudentPurgeService</c> xóa vĩnh viễn sau 30 ngày.
    /// Document cũ không có field này → deserialize thành null (không cần migration).
    /// </summary>
    public DateTime? DeletedAt { get; set; }
}
