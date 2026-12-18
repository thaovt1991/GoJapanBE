namespace GoJapanBE.DTOs;

// ── Luyện nghe ──

public record UpsertListeningRequest(
    string Title,
    string? Description,
    string AudioUrl,
    // audio | video (rỗng = audio)
    string? MediaType,
    string? Transcript,
    string? Translation,
    int Order,
    bool IsPublished,
    List<UpsertListeningQuestionRequest>? Questions,
    // Ảnh minh họa theo thứ tự hiển thị (null = không có ảnh)
    List<string>? ImageUrls = null,
    // Thời gian làm bài tập (phút), 0 = không giới hạn
    int TimeLimitMinutes = 0);

public record UpsertListeningQuestionRequest(
    string? QuestionId,
    string Content,
    List<UpsertQuizOptionRequest> Options,
    string? CorrectOptionId,
    // Vị trí đáp án đúng trong Options — dùng khi option mới chưa có OptionId
    int? CorrectOptionIndex,
    string? Explanation);

public record ListeningQuestionDto(
    string QuestionId,
    string Content,
    List<QuizOptionDto> Options,
    string CorrectOptionId,
    string Explanation);

/// <summary>Admin — kèm đáp án. Học viên dùng <see cref="StudentListeningExerciseDto"/> (ẩn đáp án).</summary>
public record ListeningExerciseDto(
    string Id,
    string CourseId,
    string Title,
    string Description,
    string AudioUrl,
    string MediaType,
    string Transcript,
    string Translation,
    int Order,
    bool IsPublished,
    List<ListeningQuestionDto> Questions,
    List<string> ImageUrls,
    int TimeLimitMinutes,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary>Câu hỏi gửi cho học viên khi làm bài — không có đáp án đúng / giải thích.</summary>
public record PracticeQuestionDto(
    string QuestionId,
    string Content,
    List<QuizOptionDto> Options);

/// <summary>
/// Bài luyện nghe cho học viên. Bài có câu hỏi thì lời thoại / bản dịch để rỗng (lộ đáp án),
/// chỉ trả về trong kết quả sau khi nộp — HasTranscript / HasTranslation cho biết bài có hay không.
/// </summary>
public record StudentListeningExerciseDto(
    string Id,
    string CourseId,
    string Title,
    string Description,
    string AudioUrl,
    string MediaType,
    string Transcript,
    string Translation,
    bool HasTranscript,
    bool HasTranslation,
    int Order,
    int TimeLimitMinutes,
    List<PracticeQuestionDto> Questions,
    List<string> ImageUrls,
    DateTime UpdatedAt);

// ── Kanji ──

public record KanjiExampleDto(string Word, string Reading, string Meaning);

public record UpsertKanjiRequest(
    string Character,
    string? OnReading,
    string? KunReading,
    string? HanViet,
    string Meaning,
    int StrokeCount,
    string? Group,
    int Order,
    List<KanjiExampleDto>? Examples);

public record KanjiItemDto(
    string Id,
    string CourseId,
    string Character,
    string OnReading,
    string KunReading,
    string HanViet,
    string Meaning,
    int StrokeCount,
    string Group,
    int Order,
    List<KanjiExampleDto> Examples,
    DateTime UpdatedAt);

public record DeleteManyRequest(List<string> Ids);

// ── Đọc hiểu / Ngữ pháp ──

public record UpsertStudyArticleRequest(
    string Title,
    string? Description,
    // HTML từ trình soạn thảo
    string Content,
    int Order,
    bool IsPublished,
    List<UpsertListeningQuestionRequest>? Questions,
    // Thời gian làm bài tập (phút), 0 = không giới hạn
    int TimeLimitMinutes = 0);

/// <summary>Admin — kèm đáp án. Học viên dùng <see cref="StudentStudyArticleDto"/> (ẩn đáp án).</summary>
public record StudyArticleDto(
    string Id,
    string CourseId,
    string Title,
    string Description,
    string Content,
    int Order,
    bool IsPublished,
    List<ListeningQuestionDto> Questions,
    int TimeLimitMinutes,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary>Bài đọc hiểu / ngữ pháp / bài tập Kanji cho học viên — câu hỏi không kèm đáp án.</summary>
public record StudentStudyArticleDto(
    string Id,
    string CourseId,
    string Title,
    string Description,
    string Content,
    int Order,
    int TimeLimitMinutes,
    List<PracticeQuestionDto> Questions,
    DateTime UpdatedAt);

// ── Làm / nộp bài tập ──

public record PracticeAnswerItem(string QuestionId, string? SelectedOptionId);

/// <summary>Lưu nháp hoặc nộp bài: danh sách câu trả lời (câu bỏ trống có thể không gửi).</summary>
public record PracticeAnswersRequest(List<PracticeAnswerItem>? Answers);

/// <summary>Lượt làm bài đang mở. RemainingSeconds = -1 khi không giới hạn thời gian.</summary>
public record PracticeStartDto(
    string SubmissionId,
    string Kind,
    string ExerciseId,
    DateTime StartedAt,
    int TimeLimitMinutes,
    DateTime? ExpiresAt,
    int RemainingSeconds,
    List<PracticeAnswerItem> Answers);

public record PracticeAnswerDto(string QuestionId, string SelectedOptionId, bool IsCorrect);

/// <summary>Tóm tắt một lượt làm bài tập (danh sách của học viên / giáo viên).</summary>
public record PracticeSubmissionDto(
    string Id,
    string CourseId,
    string Kind,
    string ExerciseId,
    string ExerciseTitle,
    string UserId,
    string StudentName,
    string StudentEmail,
    DateTime StartedAt,
    int TimeLimitMinutes,
    DateTime? SubmittedAt,
    bool AutoSubmitted,
    int CorrectCount,
    int TotalQuestions,
    double AutoScore,
    double? TeacherScore,
    // Điểm cuối: điểm giáo viên chấm nếu có, không thì điểm tự chấm
    double FinalScore,
    string TeacherComment,
    DateTime? ReviewedAt,
    string? ReviewedByName,
    List<PracticeAnswerDto> Answers);

/// <summary>
/// Chi tiết bài đã nộp: kèm câu hỏi có đáp án + giải thích (lấy theo nội dung bài hiện tại; bài đã bị xóa → rỗng),
/// và lời thoại / bản dịch nếu là bài luyện nghe.
/// </summary>
public record PracticeSubmissionDetailDto(
    PracticeSubmissionDto Submission,
    List<ListeningQuestionDto> Questions,
    string Transcript,
    string Translation);

/// <summary>Giáo viên đánh giá: TeacherScore null = dùng điểm tự chấm.</summary>
public record ReviewPracticeSubmissionRequest(double? TeacherScore, string? TeacherComment);

public record AdminPracticeSubmissionsQuery(
    string? Kind,
    string? ExerciseId,
    string? StudentSearch,
    // all | pending (chưa đánh giá) | reviewed
    string? Status);
