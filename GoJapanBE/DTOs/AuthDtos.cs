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
    string? CurrentCourseTitle);

public record UpdateCurrentCourseRequest(string CourseId);

public record EnrollRequest(string CourseId);

public record LessonVocabularyDto(string Word, string Reading, string Meaning);

public record LessonDto(string LessonId, string Title, string Content, int Order, List<LessonVocabularyDto> Vocabularies);

public static class LessonMapping
{
    public static LessonDto ToDto(this Lesson lesson) =>
        new(lesson.LessonId, lesson.Title, lesson.Content, lesson.Order,
            (lesson.Vocabularies ?? [])
                .Select(v => new LessonVocabularyDto(v.Word, v.Reading, v.Meaning))
                .ToList());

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

public record LessonSummaryDto(string LessonId, string Title, int Order);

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

public record CreateLessonRequest(string Title, string Content, int Order, List<LessonVocabularyDto>? Vocabularies = null);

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

public record UpdateLessonRequest(string? LessonId, string Title, string Content, int Order, List<LessonVocabularyDto>? Vocabularies = null);

public record CourseResponse(
    string CourseId,
    string Id,
    string Title,
    string Description,
    string Lecturer,
    string Duration,
    decimal Price,
    bool IsHidden,
    List<LessonSummaryDto> Lessons,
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
