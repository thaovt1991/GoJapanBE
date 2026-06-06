namespace GoJapanBE.DTOs;

public record LearningProgressDto(
    string Id,
    string UserId,
    string CourseId,
    string CurrentLessonId,
    string? CurrentLessonTitle,
    IReadOnlyList<string> CompletedLessonIds,
    int ProgressPercentage,
    int TotalLessons,
    DateTime UpdatedAt);

public record UpdateCurrentLessonRequest(string CourseId, string LessonId);

public record CompleteLessonRequest(string CourseId, string LessonId);

/// <summary>Tiến độ học tập hiển thị trong Admin xem chi tiết học viên.</summary>
public record StudentCourseProgressDto(
    string CourseId,
    string CourseTitle,
    string? CurrentLessonId,
    string? CurrentLessonTitle,
    int ProgressPercentage,
    int TotalLessons,
    int CompletedLessons,
    DateTime? UpdatedAt);
