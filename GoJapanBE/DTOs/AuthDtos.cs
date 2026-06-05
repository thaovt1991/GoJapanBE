namespace GoJapanBE.DTOs;

public record RegisterRequest(string Username, string Password);

public record LoginRequest(string Username, string Password);

public record PublicKeyResponse(string PublicKey);

public record AuthResponse(string Token, string UserId, string Username, string Role);

public record EnrollRequest(string CourseId);

public record LessonDto(string LessonId, string Title, string Content, int Order);

public record LessonSummaryDto(string LessonId, string Title, int Order);

public record CreateCourseRequest(
    string Title,
    string Description,
    string Lecturer,
    string Duration,
    decimal Price,
    List<CreateLessonRequest> Lessons);

public record CreateLessonRequest(string Title, string Content, int Order);

public record CourseResponse(
    string Id,
    string Title,
    string Description,
    string Lecturer,
    string Duration,
    decimal Price,
    List<LessonSummaryDto> Lessons);

public record CourseDetailResponse(
    string Id,
    string Title,
    string Description,
    string Lecturer,
    string Duration,
    decimal Price,
    List<LessonDto> Lessons);

public record ApiErrorResponse(string Message);
