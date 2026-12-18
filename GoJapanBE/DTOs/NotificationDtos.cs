namespace GoJapanBE.DTOs;

/// <summary>Thông báo real-time gửi tới nhóm Admin.</summary>
public record AdminNotificationDto(
    string Type,
    string SenderName,
    string Content,
    DateTime Timestamp,
    string? SenderId = null,
    string? RegistrationId = null);

/// <summary>Thông báo real-time gửi đích danh tới học viên (Clients.User).</summary>
public record StudentNotificationDto(
    string Type,
    string SenderName,
    string Content,
    DateTime Timestamp,
    bool? IsApproved = null,
    string? CourseId = null,
    string? CourseName = null,
    // Practice_Reviewed: mở đúng bài tập + kết quả bài nộp (listening | reading | grammar | kanji-exercise)
    string? PracticeKind = null,
    string? ExerciseId = null,
    string? SubmissionId = null);
