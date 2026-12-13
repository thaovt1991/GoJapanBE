namespace GoJapanBE.DTOs;

// ── Admin request / response ──

public record CreateQuizRequest(
    string Title,
    string Description,
    string QuizType,
    int TimeLimitMinutes,
    int PassingScorePercent,
    int Order,
    bool IsPublished,
    List<UpsertQuizQuestionRequest> Questions);

public record UpdateQuizRequest(
    string Title,
    string Description,
    string QuizType,
    int TimeLimitMinutes,
    int PassingScorePercent,
    int Order,
    bool IsPublished,
    List<UpsertQuizQuestionRequest> Questions);

public record UpsertQuizQuestionRequest(
    string? QuestionId,
    string Content,
    string? AudioUrl,
    string? Passage,
    bool IsWriting,
    List<UpsertQuizOptionRequest> Options,
    string? CorrectOptionId,
    string? CorrectTextAnswer,
    int Points,
    int Order,
    // Ảnh minh họa theo thứ tự hiển thị (null = không có ảnh)
    List<string>? ImageUrls = null);

public record UpsertQuizOptionRequest(string? OptionId, string Text);

public record QuizOptionDto(string OptionId, string Text);

public record QuizQuestionAdminDto(
    string QuestionId,
    string Content,
    string? AudioUrl,
    string? Passage,
    bool IsWriting,
    List<QuizOptionDto> Options,
    string? CorrectOptionId,
    string? CorrectTextAnswer,
    int Points,
    int Order,
    List<string> ImageUrls);

public record QuizAdminDto(
    string Id,
    string CourseId,
    string Title,
    string Description,
    string QuizType,
    int TimeLimitMinutes,
    int PassingScorePercent,
    int Order,
    bool IsPublished,
    int QuestionCount,
    List<QuizQuestionAdminDto> Questions,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record QuizSummaryAdminDto(
    string Id,
    string CourseId,
    string Title,
    string Description,
    string QuizType,
    int TimeLimitMinutes,
    int PassingScorePercent,
    int Order,
    bool IsPublished,
    int QuestionCount,
    DateTime UpdatedAt);

// ── Student (không lộ đáp án khi đang làm) ──

public record QuizSummaryStudentDto(
    string Id,
    string CourseId,
    string Title,
    string Description,
    string QuizType,
    int TimeLimitMinutes,
    int PassingScorePercent,
    int Order,
    int QuestionCount,
    QuizAttemptSummaryDto? LatestAttempt);

public record QuizQuestionStudentDto(
    string QuestionId,
    string Content,
    string? AudioUrl,
    string? Passage,
    bool IsWriting,
    List<QuizOptionDto> Options,
    int Points,
    int Order,
    List<string> ImageUrls);

public record QuizTakeDto(
    string AttemptId,
    string QuizId,
    string CourseId,
    string Title,
    string Description,
    string QuizType,
    int TimeLimitMinutes,
    int PassingScorePercent,
    DateTime StartedAt,
    DateTime? ExpiresAt,
    int RemainingSeconds,
    List<QuizQuestionStudentDto> Questions);

public record SubmitQuizAnswerItem(string QuestionId, string? SelectedOptionId, string? TextAnswer);

public record SubmitQuizRequest(List<SubmitQuizAnswerItem> Answers);

public record QuizAnswerResultDto(
    string QuestionId,
    string Content,
    string? AudioUrl,
    string? Passage,
    bool IsWriting,
    List<QuizOptionDto> Options,
    string? SelectedOptionId,
    string? TextAnswer,
    string? CorrectOptionId,
    string? CorrectTextAnswer,
    bool IsCorrect,
    double PointsEarned,
    int Points,
    int Order,
    List<string> ImageUrls);

public record QuizResultDto(
    string AttemptId,
    string QuizId,
    string CourseId,
    string Title,
    string QuizType,
    string Status,
    DateTime StartedAt,
    DateTime? SubmittedAt,
    int TimeLimitMinutes,
    double Score,
    double MaxScore,
    double Percentage,
    bool IsPassed,
    int PassingScorePercent,
    List<QuizAnswerResultDto> Answers);

public record QuizAttemptSummaryDto(
    string AttemptId,
    string Status,
    DateTime StartedAt,
    DateTime? SubmittedAt,
    double Percentage,
    bool IsPassed);

/// <summary>Lịch sử làm bài (học viên / admin) kèm tên bài và học viên.</summary>
public record QuizAttemptHistoryItemDto(
    string AttemptId,
    string QuizId,
    string QuizTitle,
    string CourseId,
    string? CourseTitle,
    string QuizType,
    string UserId,
    string? UserFullName,
    string? Username,
    string Status,
    DateTime StartedAt,
    DateTime? SubmittedAt,
    double Score,
    double MaxScore,
    double Percentage,
    bool IsPassed);
