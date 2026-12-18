using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

/// <summary>Luyện nghe, Luyện Kanji (chữ + bài tập), Đọc hiểu, Ngữ pháp theo khóa học. Làm / nộp bài: xem PracticeSubmissionService.</summary>
public interface IPracticeService
{
    // ── Luyện nghe: Admin ──
    Task<List<ListeningExerciseDto>> ListAdminListeningAsync(string courseId);
    Task<ListeningExerciseDto?> GetAdminListeningAsync(string courseId, string id);
    Task<(bool Success, string? Error, ListeningExerciseDto? Response)> CreateListeningAsync(string courseId, UpsertListeningRequest request);
    Task<(bool Success, string? Error, ListeningExerciseDto? Response)> UpdateListeningAsync(string courseId, string id, UpsertListeningRequest request);
    Task<(bool Success, string? Error)> DeleteListeningAsync(string courseId, string id);

    // ── Luyện nghe: học viên (chỉ bài đã công bố) ──
    Task<(bool Success, string? Error, List<StudentListeningExerciseDto>? Items)> ListStudentListeningAsync(string courseId, string userId, string role);

    // ── Kanji: Admin ──
    Task<List<KanjiItemDto>> ListAdminKanjiAsync(string courseId);
    Task<(bool Success, string? Error, KanjiItemDto? Response)> CreateKanjiAsync(string courseId, UpsertKanjiRequest request);
    Task<(bool Success, string? Error, KanjiItemDto? Response)> UpdateKanjiAsync(string courseId, string id, UpsertKanjiRequest request);
    Task<(bool Success, string? Error)> DeleteKanjiAsync(string courseId, string id);
    Task<(bool Success, string? Error, long Deleted)> DeleteManyKanjiAsync(string courseId, List<string> ids);

    // ── Kanji: học viên ──
    Task<(bool Success, string? Error, List<KanjiItemDto>? Items)> ListStudentKanjiAsync(string courseId, string userId, string role);

    // ── Đọc hiểu / Ngữ pháp / Bài tập Kanji (kind: xem StudyArticleKinds) ──
    Task<List<StudyArticleDto>> ListAdminArticlesAsync(string kind, string courseId);
    Task<StudyArticleDto?> GetAdminArticleAsync(string kind, string courseId, string id);
    Task<(bool Success, string? Error, StudyArticleDto? Response)> CreateArticleAsync(string kind, string courseId, UpsertStudyArticleRequest request);
    Task<(bool Success, string? Error, StudyArticleDto? Response)> UpdateArticleAsync(string kind, string courseId, string id, UpsertStudyArticleRequest request);
    Task<(bool Success, string? Error)> DeleteArticleAsync(string kind, string courseId, string id);
    Task<(bool Success, string? Error, List<StudentStudyArticleDto>? Items)> ListStudentArticlesAsync(string kind, string courseId, string userId, string role);
}

public class PracticeService : IPracticeService
{
    private const int MaxTextLength = 20_000;
    private const int MaxListeningImages = 20;
    /// <summary>Số câu hỏi tối đa / bài — khớp FE (MAX_PRACTICE_QUESTIONS).</summary>
    private const int MaxQuestions = 100;
    /// <summary>Độ dài tối đa nội dung HTML bài đọc hiểu / ngữ pháp (ảnh là link, không nhúng base64).</summary>
    private const int MaxArticleContentLength = 500_000;

    private readonly IMongoDbContext _context;
    private readonly IContentImageCleaner _imageCleaner;

    public PracticeService(IMongoDbContext context, IContentImageCleaner imageCleaner)
    {
        _context = context;
        _imageCleaner = imageCleaner;
    }

    // ════════════════════ Luyện nghe ════════════════════

    public async Task<List<ListeningExerciseDto>> ListAdminListeningAsync(string courseId)
    {
        var items = await _context.ListeningExercises
            .Find(x => x.CourseId == courseId)
            .SortBy(x => x.Order).ThenBy(x => x.CreatedAt)
            .ToListAsync();
        return items.Select(MapListening).ToList();
    }

    public async Task<ListeningExerciseDto?> GetAdminListeningAsync(string courseId, string id)
    {
        var item = await FindListeningAsync(courseId, id);
        return item is null ? null : MapListening(item);
    }

    public async Task<(bool Success, string? Error, ListeningExerciseDto? Response)> CreateListeningAsync(
        string courseId, UpsertListeningRequest request)
    {
        if (!await CourseExistsAsync(courseId))
            return (false, "Không tìm thấy khóa học.", null);

        var (error, questions) = ValidateListening(request);
        if (error is not null) return (false, error, null);

        var item = new ListeningExercise
        {
            CourseId = courseId,
            CreatedAt = DateTime.UtcNow
        };
        ApplyListening(item, request, questions!);

        await _context.ListeningExercises.InsertOneAsync(item);
        return (true, null, MapListening(item));
    }

    public async Task<(bool Success, string? Error, ListeningExerciseDto? Response)> UpdateListeningAsync(
        string courseId, string id, UpsertListeningRequest request)
    {
        var item = await FindListeningAsync(courseId, id);
        if (item is null)
            return (false, "Không tìm thấy bài luyện nghe.", null);

        var (error, questions) = ValidateListening(request);
        if (error is not null) return (false, error, null);

        var oldImages = item.ImageUrls ?? [];
        ApplyListening(item, request, questions!);
        await _context.ListeningExercises.ReplaceOneAsync(x => x.Id == item.Id, item);

        // Ảnh bị gỡ khỏi bài → xóa luôn file trên Cloudinary (chỉ sau khi lưu thành công)
        await _imageCleaner.DeleteIfUnusedAsync(oldImages.Except(item.ImageUrls));
        return (true, null, MapListening(item));
    }

    public async Task<(bool Success, string? Error)> DeleteListeningAsync(string courseId, string id)
    {
        if (!IsObjectId(id)) return (false, "Không tìm thấy bài luyện nghe.");

        var item = await _context.ListeningExercises.FindOneAndDeleteAsync(x => x.Id == id && x.CourseId == courseId);
        if (item is null) return (false, "Không tìm thấy bài luyện nghe.");

        await _context.PracticeSubmissions.DeleteManyAsync(s => s.Kind == PracticeKinds.Listening && s.ExerciseId == id);
        await _imageCleaner.DeleteIfUnusedAsync(item.ImageUrls ?? []);
        return (true, null);
    }

    public async Task<(bool Success, string? Error, List<StudentListeningExerciseDto>? Items)> ListStudentListeningAsync(
        string courseId, string userId, string role)
    {
        if (!await CanAccessCourseAsync(courseId, userId, role))
            return (false, "Bạn không có quyền truy cập khóa học này.", null);

        var items = await _context.ListeningExercises
            .Find(x => x.CourseId == courseId && x.IsPublished)
            .SortBy(x => x.Order).ThenBy(x => x.CreatedAt)
            .ToListAsync();
        return (true, null, items.Select(MapStudentListening).ToList());
    }

    private static (string? Error, List<ListeningQuestion>? Questions) ValidateListening(UpsertListeningRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return ("Tiêu đề không được để trống.", null);
        if (request.Title.Trim().Length > 200)
            return ("Tiêu đề tối đa 200 ký tự.", null);
        if (string.IsNullOrWhiteSpace(request.AudioUrl))
            return ("Bài luyện nghe phải có file hoặc link audio / video.", null);
        if (!Uri.TryCreate(request.AudioUrl.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return ("Link audio / video không hợp lệ (phải bắt đầu bằng http:// hoặc https://).", null);
        if ((request.Transcript?.Length ?? 0) > MaxTextLength || (request.Translation?.Length ?? 0) > MaxTextLength)
            return ($"Lời thoại / bản dịch tối đa {MaxTextLength} ký tự.", null);

        var images = request.ImageUrls ?? [];
        if (images.Count > MaxListeningImages)
            return ($"Bài luyện nghe tối đa {MaxListeningImages} ảnh.", null);
        foreach (var url in images)
        {
            if (string.IsNullOrWhiteSpace(url)
                || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var imageUri)
                || (imageUri.Scheme != Uri.UriSchemeHttp && imageUri.Scheme != Uri.UriSchemeHttps))
                return ("Link ảnh không hợp lệ (phải bắt đầu bằng http:// hoặc https://).", null);
        }

        var timeError = ValidateTimeLimit(request.TimeLimitMinutes);
        if (timeError is not null) return (timeError, null);

        return ValidateQuestions(request.Questions);
    }

    private static string? ValidateTimeLimit(int minutes) =>
        minutes < 0 || minutes > PracticeKinds.MaxTimeLimitMinutes
            ? $"Thời gian làm bài phải từ 0 đến {PracticeKinds.MaxTimeLimitMinutes} phút (0 = không giới hạn)."
            : null;

    /// <summary>Kiểm tra câu trắc nghiệm bài tập — dùng chung cho luyện nghe, đọc hiểu, ngữ pháp.</summary>
    private static (string? Error, List<ListeningQuestion>? Questions) ValidateQuestions(
        List<UpsertListeningQuestionRequest>? requestQuestions)
    {
        var questions = new List<ListeningQuestion>();
        var requests = requestQuestions ?? [];
        for (var i = 0; i < requests.Count; i++)
        {
            var q = requests[i];
            var label = $"Câu {i + 1}";
            if (string.IsNullOrWhiteSpace(q.Content))
                return ($"{label}: nội dung câu hỏi không được để trống.", null);

            var options = (q.Options ?? [])
                .Where(o => !string.IsNullOrWhiteSpace(o.Text))
                .Select(o => new QuizOption
                {
                    OptionId = string.IsNullOrWhiteSpace(o.OptionId) ? Guid.NewGuid().ToString() : o.OptionId!,
                    Text = o.Text.Trim()
                })
                .ToList();
            if (options.Count < 2)
                return ($"{label}: cần ít nhất 2 đáp án.", null);

            string? correctId = null;
            if (q.CorrectOptionIndex is int idx && idx >= 0 && idx < options.Count)
                correctId = options[idx].OptionId;
            else if (!string.IsNullOrWhiteSpace(q.CorrectOptionId) && options.Any(o => o.OptionId == q.CorrectOptionId))
                correctId = q.CorrectOptionId;
            if (correctId is null)
                return ($"{label}: chưa chọn đáp án đúng.", null);

            questions.Add(new ListeningQuestion
            {
                QuestionId = string.IsNullOrWhiteSpace(q.QuestionId) ? Guid.NewGuid().ToString() : q.QuestionId!,
                Content = q.Content.Trim(),
                Options = options,
                CorrectOptionId = correctId,
                Explanation = q.Explanation?.Trim() ?? string.Empty
            });
        }

        return (null, questions);
    }

    private static void ApplyListening(ListeningExercise item, UpsertListeningRequest request, List<ListeningQuestion> questions)
    {
        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim() ?? string.Empty;
        item.AudioUrl = request.AudioUrl.Trim();
        item.MediaType = ListeningMediaTypes.Normalize(request.MediaType);
        item.Transcript = request.Transcript?.Trim() ?? string.Empty;
        item.Translation = request.Translation?.Trim() ?? string.Empty;
        item.ImageUrls = (request.ImageUrls ?? []).Select(u => u.Trim()).Distinct().ToList();
        item.Order = request.Order;
        item.IsPublished = request.IsPublished;
        item.Questions = questions;
        item.TimeLimitMinutes = request.TimeLimitMinutes;
        item.UpdatedAt = DateTime.UtcNow;
    }

    private async Task<ListeningExercise?> FindListeningAsync(string courseId, string id) =>
        !IsObjectId(id)
            ? null
            : await _context.ListeningExercises.Find(x => x.Id == id && x.CourseId == courseId).FirstOrDefaultAsync();

    private static ListeningExerciseDto MapListening(ListeningExercise x) => new(
        x.Id,
        x.CourseId,
        x.Title,
        x.Description,
        x.AudioUrl,
        ListeningMediaTypes.Normalize(x.MediaType),
        x.Transcript,
        x.Translation,
        x.Order,
        x.IsPublished,
        x.Questions.Select(MapQuestion).ToList(),
        x.ImageUrls ?? [],
        x.TimeLimitMinutes,
        x.CreatedAt,
        x.UpdatedAt);

    /// <summary>Bản cho học viên: ẩn đáp án; bài có câu hỏi thì ẩn lời thoại / bản dịch tới khi nộp.</summary>
    private static StudentListeningExerciseDto MapStudentListening(ListeningExercise x)
    {
        var hideScript = x.Questions.Count > 0;
        return new StudentListeningExerciseDto(
            x.Id,
            x.CourseId,
            x.Title,
            x.Description,
            x.AudioUrl,
            ListeningMediaTypes.Normalize(x.MediaType),
            hideScript ? string.Empty : x.Transcript,
            hideScript ? string.Empty : x.Translation,
            !string.IsNullOrWhiteSpace(x.Transcript),
            !string.IsNullOrWhiteSpace(x.Translation),
            x.Order,
            x.TimeLimitMinutes,
            x.Questions.Select(MapStudentQuestion).ToList(),
            x.ImageUrls ?? [],
            x.UpdatedAt);
    }

    // ════════════════════ Đọc hiểu / Ngữ pháp / Bài tập Kanji ════════════════════

    public async Task<List<StudyArticleDto>> ListAdminArticlesAsync(string kind, string courseId)
    {
        var items = await Articles(kind)
            .Find(x => x.CourseId == courseId)
            .SortBy(x => x.Order).ThenBy(x => x.CreatedAt)
            .ToListAsync();
        return items.Select(MapArticle).ToList();
    }

    public async Task<StudyArticleDto?> GetAdminArticleAsync(string kind, string courseId, string id)
    {
        var item = await FindArticleAsync(kind, courseId, id);
        return item is null ? null : MapArticle(item);
    }

    public async Task<(bool Success, string? Error, StudyArticleDto? Response)> CreateArticleAsync(
        string kind, string courseId, UpsertStudyArticleRequest request)
    {
        if (!await CourseExistsAsync(courseId))
            return (false, "Không tìm thấy khóa học.", null);

        var (error, questions) = ValidateArticle(kind, request);
        if (error is not null) return (false, error, null);

        var item = new StudyArticle { CourseId = courseId, CreatedAt = DateTime.UtcNow };
        ApplyArticle(item, request, questions!);

        await Articles(kind).InsertOneAsync(item);
        return (true, null, MapArticle(item));
    }

    public async Task<(bool Success, string? Error, StudyArticleDto? Response)> UpdateArticleAsync(
        string kind, string courseId, string id, UpsertStudyArticleRequest request)
    {
        var item = await FindArticleAsync(kind, courseId, id);
        if (item is null)
            return (false, $"Không tìm thấy {StudyArticleKinds.Label(kind)}.", null);

        var (error, questions) = ValidateArticle(kind, request);
        if (error is not null) return (false, error, null);

        // Ảnh bị gỡ khỏi nội dung do job LessonContentImageCleanupService dọn (giống nội dung bài học)
        ApplyArticle(item, request, questions!);
        await Articles(kind).ReplaceOneAsync(x => x.Id == item.Id, item);
        return (true, null, MapArticle(item));
    }

    public async Task<(bool Success, string? Error)> DeleteArticleAsync(string kind, string courseId, string id)
    {
        var notFound = $"Không tìm thấy {StudyArticleKinds.Label(kind)}.";
        if (!IsObjectId(id)) return (false, notFound);

        var result = await Articles(kind).DeleteOneAsync(x => x.Id == id && x.CourseId == courseId);
        if (result.DeletedCount == 0) return (false, notFound);

        await _context.PracticeSubmissions.DeleteManyAsync(s => s.Kind == kind && s.ExerciseId == id);
        return (true, null);
    }

    public async Task<(bool Success, string? Error, List<StudentStudyArticleDto>? Items)> ListStudentArticlesAsync(
        string kind, string courseId, string userId, string role)
    {
        if (!await CanAccessCourseAsync(courseId, userId, role))
            return (false, "Bạn không có quyền truy cập khóa học này.", null);

        var items = await Articles(kind)
            .Find(x => x.CourseId == courseId && x.IsPublished)
            .SortBy(x => x.Order).ThenBy(x => x.CreatedAt)
            .ToListAsync();
        return (true, null, items.Select(MapStudentArticle).ToList());
    }

    private IMongoCollection<StudyArticle> Articles(string kind) => kind switch
    {
        StudyArticleKinds.Reading => _context.ReadingLessons,
        StudyArticleKinds.Grammar => _context.GrammarLessons,
        StudyArticleKinds.KanjiExercise => _context.KanjiExercises,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Loại bài không hợp lệ.")
    };

    private async Task<StudyArticle?> FindArticleAsync(string kind, string courseId, string id) =>
        !IsObjectId(id)
            ? null
            : await Articles(kind).Find(x => x.Id == id && x.CourseId == courseId).FirstOrDefaultAsync();

    private static (string? Error, List<ListeningQuestion>? Questions) ValidateArticle(
        string kind, UpsertStudyArticleRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return ("Tiêu đề không được để trống.", null);
        if (request.Title.Trim().Length > 200)
            return ("Tiêu đề tối đa 200 ký tự.", null);
        if ((request.Description?.Trim().Length ?? 0) > 1000)
            return ("Mô tả tối đa 1000 ký tự.", null);
        // Bài tập Kanji: nội dung (hướng dẫn) không bắt buộc nhưng phải có câu hỏi
        if (kind == StudyArticleKinds.KanjiExercise)
        {
            if ((request.Questions?.Count ?? 0) == 0)
                return ("Bài tập Kanji cần ít nhất 1 câu hỏi.", null);
        }
        else if (string.IsNullOrWhiteSpace(request.Content))
            return ($"Nội dung {StudyArticleKinds.Label(kind)} không được để trống.", null);
        if ((request.Content?.Length ?? 0) > MaxArticleContentLength)
            return ("Nội dung quá dài.", null);
        if ((request.Questions?.Count ?? 0) > MaxQuestions)
            return ($"Tối đa {MaxQuestions} câu hỏi cho một bài.", null);

        var timeError = ValidateTimeLimit(request.TimeLimitMinutes);
        if (timeError is not null) return (timeError, null);

        return ValidateQuestions(request.Questions);
    }

    private static void ApplyArticle(StudyArticle item, UpsertStudyArticleRequest request, List<ListeningQuestion> questions)
    {
        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim() ?? string.Empty;
        item.Content = request.Content ?? string.Empty;
        item.Order = request.Order;
        item.IsPublished = request.IsPublished;
        item.Questions = questions;
        item.TimeLimitMinutes = request.TimeLimitMinutes;
        item.UpdatedAt = DateTime.UtcNow;
    }

    private static StudyArticleDto MapArticle(StudyArticle x) => new(
        x.Id,
        x.CourseId,
        x.Title,
        x.Description,
        x.Content,
        x.Order,
        x.IsPublished,
        x.Questions.Select(MapQuestion).ToList(),
        x.TimeLimitMinutes,
        x.CreatedAt,
        x.UpdatedAt);

    private static StudentStudyArticleDto MapStudentArticle(StudyArticle x) => new(
        x.Id,
        x.CourseId,
        x.Title,
        x.Description,
        x.Content,
        x.Order,
        x.TimeLimitMinutes,
        x.Questions.Select(MapStudentQuestion).ToList(),
        x.UpdatedAt);

    /// <summary>Câu hỏi có đáp án + giải thích (Admin, kết quả sau khi nộp).</summary>
    internal static ListeningQuestionDto MapQuestion(ListeningQuestion q) => new(
        q.QuestionId,
        q.Content,
        q.Options.Select(o => new QuizOptionDto(o.OptionId, o.Text)).ToList(),
        q.CorrectOptionId,
        q.Explanation);

    /// <summary>Câu hỏi khi học viên làm bài — không lộ đáp án.</summary>
    private static PracticeQuestionDto MapStudentQuestion(ListeningQuestion q) => new(
        q.QuestionId,
        q.Content,
        q.Options.Select(o => new QuizOptionDto(o.OptionId, o.Text)).ToList());

    // ════════════════════ Kanji ════════════════════

    public async Task<List<KanjiItemDto>> ListAdminKanjiAsync(string courseId)
    {
        var items = await FindKanjiOfCourseAsync(courseId);
        return items.Select(MapKanji).ToList();
    }

    public async Task<(bool Success, string? Error, KanjiItemDto? Response)> CreateKanjiAsync(
        string courseId, UpsertKanjiRequest request)
    {
        if (!await CourseExistsAsync(courseId))
            return (false, "Không tìm thấy khóa học.", null);

        var error = ValidateKanji(request);
        if (error is not null) return (false, error, null);

        var character = request.Character.Trim();
        if (await _context.KanjiItems.Find(k => k.CourseId == courseId && k.Character == character).AnyAsync())
            return (false, $"Chữ {character} đã có trong khóa học.", null);

        var item = new KanjiItem { CourseId = courseId, CreatedAt = DateTime.UtcNow };
        ApplyKanji(item, request);

        await _context.KanjiItems.InsertOneAsync(item);
        return (true, null, MapKanji(item));
    }

    public async Task<(bool Success, string? Error, KanjiItemDto? Response)> UpdateKanjiAsync(
        string courseId, string id, UpsertKanjiRequest request)
    {
        if (!IsObjectId(id)) return (false, "Không tìm thấy chữ Kanji.", null);

        var item = await _context.KanjiItems.Find(k => k.Id == id && k.CourseId == courseId).FirstOrDefaultAsync();
        if (item is null) return (false, "Không tìm thấy chữ Kanji.", null);

        var error = ValidateKanji(request);
        if (error is not null) return (false, error, null);

        var character = request.Character.Trim();
        if (await _context.KanjiItems.Find(k => k.CourseId == courseId && k.Character == character && k.Id != id).AnyAsync())
            return (false, $"Chữ {character} đã có trong khóa học.", null);

        ApplyKanji(item, request);
        await _context.KanjiItems.ReplaceOneAsync(k => k.Id == item.Id, item);
        return (true, null, MapKanji(item));
    }

    public async Task<(bool Success, string? Error)> DeleteKanjiAsync(string courseId, string id)
    {
        if (!IsObjectId(id)) return (false, "Không tìm thấy chữ Kanji.");

        var result = await _context.KanjiItems.DeleteOneAsync(k => k.Id == id && k.CourseId == courseId);
        return result.DeletedCount == 0 ? (false, "Không tìm thấy chữ Kanji.") : (true, null);
    }

    public async Task<(bool Success, string? Error, long Deleted)> DeleteManyKanjiAsync(string courseId, List<string> ids)
    {
        var validIds = (ids ?? []).Where(IsObjectId).Distinct().ToList();
        if (validIds.Count == 0) return (false, "Chưa chọn chữ Kanji nào.", 0);

        var result = await _context.KanjiItems.DeleteManyAsync(k => k.CourseId == courseId && validIds.Contains(k.Id));
        return (true, null, result.DeletedCount);
    }

    public async Task<(bool Success, string? Error, List<KanjiItemDto>? Items)> ListStudentKanjiAsync(
        string courseId, string userId, string role)
    {
        if (!await CanAccessCourseAsync(courseId, userId, role))
            return (false, "Bạn không có quyền truy cập khóa học này.", null);

        var items = await FindKanjiOfCourseAsync(courseId);
        return (true, null, items.Select(MapKanji).ToList());
    }

    private Task<List<KanjiItem>> FindKanjiOfCourseAsync(string courseId) =>
        _context.KanjiItems
            .Find(k => k.CourseId == courseId)
            .SortBy(k => k.Order).ThenBy(k => k.CreatedAt)
            .ToListAsync();

    private static string? ValidateKanji(UpsertKanjiRequest request)
    {
        var character = request.Character?.Trim() ?? string.Empty;
        if (character.Length == 0)
            return "Chưa nhập chữ Kanji.";
        if (character.Length > 10)
            return "Chữ Kanji tối đa 10 ký tự.";
        if (string.IsNullOrWhiteSpace(request.Meaning))
            return "Chưa nhập nghĩa tiếng Việt.";
        if (request.StrokeCount < 0 || request.StrokeCount > 64)
            return "Số nét không hợp lệ.";
        if ((request.Examples?.Count ?? 0) > 20)
            return "Tối đa 20 từ ví dụ cho một chữ.";
        return null;
    }

    private static void ApplyKanji(KanjiItem item, UpsertKanjiRequest request)
    {
        item.Character = request.Character.Trim();
        item.OnReading = request.OnReading?.Trim() ?? string.Empty;
        item.KunReading = request.KunReading?.Trim() ?? string.Empty;
        item.HanViet = request.HanViet?.Trim() ?? string.Empty;
        item.Meaning = request.Meaning.Trim();
        item.StrokeCount = request.StrokeCount;
        item.Group = request.Group?.Trim() ?? string.Empty;
        item.Order = request.Order;
        item.Examples = (request.Examples ?? [])
            .Where(e => !string.IsNullOrWhiteSpace(e.Word))
            .Select(e => new KanjiExample
            {
                Word = e.Word.Trim(),
                Reading = e.Reading?.Trim() ?? string.Empty,
                Meaning = e.Meaning?.Trim() ?? string.Empty
            })
            .ToList();
        item.UpdatedAt = DateTime.UtcNow;
    }

    private static KanjiItemDto MapKanji(KanjiItem k) => new(
        k.Id,
        k.CourseId,
        k.Character,
        k.OnReading,
        k.KunReading,
        k.HanViet,
        k.Meaning,
        k.StrokeCount,
        k.Group,
        k.Order,
        k.Examples.Select(e => new KanjiExampleDto(e.Word, e.Reading, e.Meaning)).ToList(),
        k.UpdatedAt);

    // ════════════════════ Helpers ════════════════════

    private static bool IsObjectId(string? id) => MongoDB.Bson.ObjectId.TryParse(id, out _);

    private async Task<bool> CourseExistsAsync(string courseId) =>
        await _context.Courses.Find(c => c.CourseId == courseId).AnyAsync();

    private async Task<bool> CanAccessCourseAsync(string courseId, string userId, string role)
    {
        if (role == Roles.Admin) return true;

        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        return user?.EnrolledCourseIds.Contains(courseId) == true;
    }
}
