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
    List<string>? ImageUrls = null);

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

/// <summary>Dùng chung cho Admin và học viên — bài luyện tập tự chấm nên trả kèm đáp án.</summary>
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
    DateTime CreatedAt,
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
    List<UpsertListeningQuestionRequest>? Questions);

/// <summary>Dùng chung cho Admin và học viên — bài tự luyện nên trả kèm đáp án.</summary>
public record StudyArticleDto(
    string Id,
    string CourseId,
    string Title,
    string Description,
    string Content,
    int Order,
    bool IsPublished,
    List<ListeningQuestionDto> Questions,
    DateTime CreatedAt,
    DateTime UpdatedAt);
