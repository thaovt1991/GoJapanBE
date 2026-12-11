namespace GoJapanBE.DTOs;

/// <summary>Tham số truy vấn danh sách học viên (phân trang + lọc).</summary>
public record StudentListQuery(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null,
    bool? IsVerified = null,
    bool? IsOnline = null);

/// <summary>Kết quả phân trang chung.</summary>
public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);

/// <summary>Dòng tóm tắt học viên hiển thị trên bảng Admin.</summary>
public record StudentSummaryDto(
    string Id,
    string Username,
    string FullName,
    DateTime DateOfBirth,
    string Email,
    string PhoneNumber,
    bool IsVerified,
    bool IsLocked,
    bool IsOnline,
    int EnrolledCourseCount,
    DateTime CreatedAt,
    string? AvatarUrl = null);

/// <summary>Tham số truy vấn danh sách tài khoản đã xóa mềm.</summary>
public record DeletedStudentListQuery(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null);

/// <summary>Dòng tài khoản đã xóa mềm — PermanentDeleteAt = DeletedAt + 30 ngày.</summary>
public record DeletedStudentSummaryDto(
    string Id,
    string Username,
    string FullName,
    string Email,
    string PhoneNumber,
    int EnrolledCourseCount,
    DateTime DeletedAt,
    DateTime PermanentDeleteAt);

/// <summary>Khóa học đã đăng ký (tóm tắt) trong chi tiết học viên.</summary>
public record EnrolledCourseSummaryDto(
    string CourseId,
    string Title,
    string Lecturer,
    string Duration,
    decimal Price,
    decimal? SalePrice = null);

/// <summary>Chi tiết đầy đủ một học viên kèm danh sách khóa học và tiến độ học tập.</summary>
public record StudentDetailDto(
    string Id,
    string Username,
    string FullName,
    DateTime DateOfBirth,
    string Gender,
    string Email,
    string PhoneNumber,
    bool IsVerified,
    bool IsLocked,
    bool IsOnline,
    int LoginCount,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    IReadOnlyList<EnrolledCourseSummaryDto> EnrolledCourses,
    IReadOnlyList<StudentCourseProgressDto> CourseProgresses,
    string? AvatarUrl = null);

/// <summary>Payload cập nhật thông tin cơ bản học viên.</summary>
public record UpdateStudentRequest(
    string FullName,
    DateTime DateOfBirth,
    string Gender,
    string Email,
    string PhoneNumber);

/// <summary>
/// Hành động thay đổi trạng thái tài khoản.
/// lock = khóa | unlock = mở khóa | verify = kích hoạt thủ công (bypass OTP)
/// </summary>
public record ToggleStudentStatusRequest(string Action);

/// <summary>Payload gán khóa học cho học viên từ phía Admin.</summary>
public record AssignCourseRequest(string CourseId);

/// <summary>Admin đặt lại mật khẩu cho học viên — NewPassword đã mã hóa RSA từ Frontend.</summary>
public record ResetStudentPasswordRequest(string NewPassword);
