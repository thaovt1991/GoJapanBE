using GoJapanBE.Models;

namespace GoJapanBE.DTOs;

public record RegisterRequest(
    string Username,
    string Password,
    string FullName,
    DateTime DateOfBirth,
    string Gender,
    string VerificationMethod,
    string? Email,
    string? PhoneNumber);

public record VerifyOtpRequest(string Username, string OtpCode);

public record RegisterResponse(string Message, bool RequiresOtpVerification, string Username);

public record LoginRequest(string Username, string Password);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public record PublicKeyResponse(string PublicKey);

public record AuthResponse(string Token, string UserId, string Username, string Role);

public record UserProfileDto(
    string Id,
    string Username,
    string FullName,
    DateTime DateOfBirth,
    string Gender,
    int LoginCount,
    DateTime? LastLoginAt,
    bool IsOnline,
    string? CurrentCourseId,
    string? CurrentCourseTitle,
    string? AvatarUrl = null,
    string Email = "",
    string PhoneNumber = "");

/// <summary>Payload người dùng tự cập nhật hồ sơ (Email / SĐT dùng nhận OTP nên không cho tự sửa).</summary>
public record UpdateMyProfileRequest(
    string FullName,
    DateTime DateOfBirth,
    string Gender);

/// <summary>Kết quả upload ảnh đại diện.</summary>
public record AvatarResponse(string AvatarUrl);

public record UpdateCurrentCourseRequest(string CourseId);

public record EnrollRequest(string CourseId);

public record LessonVocabularyDto(string Word, string Reading, string Meaning);

public record LessonTitleStyleDto(bool Bold = false, bool Italic = false, bool Underline = false, string? Color = null);

public record LessonDto(string LessonId, string Title, string Content, int Order, List<LessonVocabularyDto> Vocabularies,
    string? ParentLessonId = null, LessonTitleStyleDto? TitleStyle = null);

public static class LessonMapping
{
    public static LessonDto ToDto(this Lesson lesson) =>
        new(lesson.LessonId, lesson.Title, lesson.Content, lesson.Order,
            (lesson.Vocabularies ?? [])
                .Select(v => new LessonVocabularyDto(v.Word, v.Reading, v.Meaning))
                .ToList(),
            lesson.ParentLessonId,
            lesson.TitleStyle is { } ts ? new LessonTitleStyleDto(ts.Bold, ts.Italic, ts.Underline, ts.Color) : null);

    /// <summary>Bảng màu tiêu đề cho phép — giữ khớp với FE (utils/lesson-title-style.ts). Đều đủ tương phản trên nền trắng.</summary>
    public static readonly HashSet<string> TitleColors = new(StringComparer.OrdinalIgnoreCase)
    {
        "#b91c1c", "#c2410c", "#a16207", "#15803d", "#0f766e", "#1d4ed8", "#4338ca", "#7e22ce", "#be185d"
    };

    /// <summary>Chuẩn hóa style tiêu đề: màu ngoài bảng → mặc định; không có gì đặc biệt → null.</summary>
    public static LessonTitleStyle? ToTitleStyle(LessonTitleStyleDto? dto)
    {
        if (dto is null) return null;
        var color = dto.Color?.Trim().ToLowerInvariant();
        if (color is not null && !TitleColors.Contains(color)) color = null;
        if (!dto.Bold && !dto.Italic && !dto.Underline && color is null) return null;
        return new LessonTitleStyle { Bold = dto.Bold, Italic = dto.Italic, Underline = dto.Underline, Color = color };
    }

    /// <summary>Cắt khoảng trắng, bỏ dòng không có Từ.</summary>
    public static List<LessonVocabulary> ToVocabularies(List<LessonVocabularyDto>? items) =>
        (items ?? [])
            .Where(v => !string.IsNullOrWhiteSpace(v.Word))
            .Select(v => new LessonVocabulary
            {
                Word = v.Word.Trim(),
                Reading = (v.Reading ?? string.Empty).Trim(),
                Meaning = (v.Meaning ?? string.Empty).Trim()
            })
            .ToList();
}

public record CreateCourseRequest(
    string CourseId,
    string Title,
    string Description,
    string Lecturer,
    string Duration,
    decimal Price,
    List<CreateLessonRequest> Lessons,
    string? ImageBase64 = null,
    decimal? SalePrice = null);

/// <param name="ClientKey">Id tạm do FE sinh để bài con tham chiếu tới bài mới.</param>
/// <param name="ParentLessonId">ClientKey của bài cha (null = bài cấp 1).</param>
public record CreateLessonRequest(string Title, string Content, int Order, List<LessonVocabularyDto>? Vocabularies = null,
    string? ClientKey = null, string? ParentLessonId = null, LessonTitleStyleDto? TitleStyle = null);

public record UpdateCourseRequest(
    string Title,
    string Description,
    string Lecturer,
    string Duration,
    decimal Price,
    bool IsHidden,
    List<UpdateLessonRequest> Lessons,
    string? ImageBase64 = null,
    decimal? SalePrice = null);

public record SetCourseVisibilityRequest(bool IsHidden);

/// <param name="ClientKey">Id tạm do FE sinh cho bài mới (chưa có LessonId).</param>
/// <param name="ParentLessonId">LessonId thật hoặc ClientKey của bài cha (null = bài cấp 1).</param>
public record UpdateLessonRequest(string? LessonId, string Title, string Content, int Order, List<LessonVocabularyDto>? Vocabularies = null,
    string? ClientKey = null, string? ParentLessonId = null, LessonTitleStyleDto? TitleStyle = null);

public record CourseResponse(
    string CourseId,
    string Id,
    string Title,
    string Description,
    string Lecturer,
    string Duration,
    decimal Price,
    bool IsHidden,
    int LessonCount, // Danh sách khóa học chỉ cần số bài — chi tiết bài học lấy qua GET /courses/{courseId}
    string ImageBase64 = "",
    decimal? SalePrice = null,
    int? EnrolledCount = null); // Số học viên đã đăng ký — chỉ trả cho Admin, null với khách / học viên

public record CourseDetailResponse(
    string CourseId,
    string Id,
    string Title,
    string Description,
    string Lecturer,
    string Duration,
    decimal Price,
    bool IsHidden,
    List<LessonDto> Lessons,
    string ImageBase64 = "",
    decimal? SalePrice = null);

public record ApiErrorResponse(string Message);
