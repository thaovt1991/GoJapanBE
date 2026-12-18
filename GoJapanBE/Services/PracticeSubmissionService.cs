using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Hubs;
using GoJapanBE.Models;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace GoJapanBE.Services;

/// <summary>
/// Làm / nộp bài tập (luyện nghe, đọc hiểu, ngữ pháp, bài tập Kanji) và giáo viên đánh giá bài nộp.
/// Luồng: Bắt đầu (tạo lượt, server giữ giờ bắt đầu) → lưu nháp câu trả lời → Nộp bài hoặc hết giờ (tự nộp bằng bản nháp)
/// → học viên xem đáp án / giải thích → giáo viên chấm lại điểm, ghi nhận xét (báo real-time cho học viên).
/// </summary>
public interface IPracticeSubmissionService
{
    // ── Học viên ──
    Task<(bool Success, string? Error, PracticeStartDto? Response)> StartAsync(string courseId, string kind, string exerciseId, string userId, string role);
    Task<(bool Success, string? Error)> SaveDraftAsync(string courseId, string submissionId, string userId, PracticeAnswersRequest request);
    Task<(bool Success, string? Error, PracticeSubmissionDetailDto? Response)> SubmitAsync(string courseId, string submissionId, string userId, PracticeAnswersRequest request);
    Task<(bool Success, string? Error, List<PracticeSubmissionDto>? Items)> ListMineAsync(string courseId, string? kind, string userId, string role);
    Task<(bool Success, string? Error, PracticeSubmissionDetailDto? Response)> GetMineAsync(string courseId, string submissionId, string userId);

    // ── Giáo viên (Admin) ──
    Task<List<PracticeSubmissionDto>> ListAdminAsync(string courseId, AdminPracticeSubmissionsQuery query);
    Task<PracticeSubmissionDetailDto?> GetAdminAsync(string courseId, string submissionId);
    Task<(bool Success, string? Error, PracticeSubmissionDto? Response)> ReviewAsync(string courseId, string submissionId, string reviewerId, ReviewPracticeSubmissionRequest request);
}

public class PracticeSubmissionService : IPracticeSubmissionService
{
    private const int MaxCommentLength = 5000;
    private const int MaxAdminListSize = 500;

    /// <summary>Loại thông báo gửi học viên khi giáo viên đánh giá bài tập.</summary>
    public const string ReviewedNotificationType = "Practice_Reviewed";

    private readonly IMongoDbContext _context;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly ILogger<PracticeSubmissionService> _logger;

    public PracticeSubmissionService(
        IMongoDbContext context,
        IHubContext<ChatHub> hubContext,
        ILogger<PracticeSubmissionService> logger)
    {
        _context = context;
        _hubContext = hubContext;
        _logger = logger;
    }

    /// <summary>Nội dung bài cần cho làm / chấm: tiêu đề, thời gian, câu hỏi (+ lời thoại nếu là luyện nghe).</summary>
    private sealed record ExerciseSnapshot(
        string Id, string Title, bool IsPublished, int TimeLimitMinutes,
        List<ListeningQuestion> Questions, string Transcript, string Translation);

    // ════════════════════ Học viên ════════════════════

    public async Task<(bool Success, string? Error, PracticeStartDto? Response)> StartAsync(
        string courseId, string kind, string exerciseId, string userId, string role)
    {
        if (!PracticeKinds.IsValid(kind))
            return (false, "Loại bài tập không hợp lệ.", null);
        if (!await CanAccessCourseAsync(courseId, userId, role))
            return (false, "Bạn không có quyền truy cập khóa học này.", null);

        var exercise = await FindExerciseAsync(kind, courseId, exerciseId);
        if (exercise is null || (!exercise.IsPublished && role != Roles.Admin))
            return (false, $"Không tìm thấy {PracticeKinds.Label(kind)}.", null);
        if (exercise.Questions.Count == 0)
            return (false, "Bài này chưa có câu hỏi bài tập.", null);

        // Đang có lượt dở dang còn hạn → làm tiếp; hết hạn → tự nộp rồi mở lượt mới
        var existing = await _context.PracticeSubmissions
            .Find(s => s.CourseId == courseId && s.UserId == userId && s.Kind == kind
                && s.ExerciseId == exerciseId && s.SubmittedAt == null)
            .SortByDescending(s => s.StartedAt)
            .FirstOrDefaultAsync();
        if (existing is not null)
        {
            if (!IsExpired(existing)) return (true, null, MapStart(existing));
            await FinalizeExpiredAsync(existing, exercise);
        }

        var submission = new PracticeSubmission
        {
            CourseId = courseId,
            Kind = kind,
            ExerciseId = exercise.Id,
            ExerciseTitle = exercise.Title,
            UserId = userId,
            StartedAt = DateTime.UtcNow,
            TimeLimitMinutes = exercise.TimeLimitMinutes,
            TotalQuestions = exercise.Questions.Count
        };
        await _context.PracticeSubmissions.InsertOneAsync(submission);
        return (true, null, MapStart(submission));
    }

    public async Task<(bool Success, string? Error)> SaveDraftAsync(
        string courseId, string submissionId, string userId, PracticeAnswersRequest request)
    {
        var submission = await FindMineAsync(courseId, submissionId, userId);
        if (submission is null) return (false, "Không tìm thấy lượt làm bài.");
        if (submission.SubmittedAt is not null) return (false, "Bài đã được nộp.");
        if (IsExpired(submission)) return (false, "Đã hết thời gian làm bài.");

        var answers = NormalizeAnswers(request.Answers);
        await _context.PracticeSubmissions.UpdateOneAsync(
            s => s.Id == submission.Id && s.SubmittedAt == null,
            Builders<PracticeSubmission>.Update.Set(s => s.Answers, answers));
        return (true, null);
    }

    public async Task<(bool Success, string? Error, PracticeSubmissionDetailDto? Response)> SubmitAsync(
        string courseId, string submissionId, string userId, PracticeAnswersRequest request)
    {
        var submission = await FindMineAsync(courseId, submissionId, userId);
        if (submission is null) return (false, "Không tìm thấy lượt làm bài.", null);

        var exercise = await FindExerciseAsync(submission.Kind, courseId, submission.ExerciseId);

        if (submission.SubmittedAt is null)
        {
            if (exercise is null)
                return (false, "Bài tập không còn tồn tại.", null);

            if (IsExpired(submission))
            {
                // Quá hạn (kể cả thời gian dung sai): không nhận đáp án mới, chấm theo bản nháp đã lưu
                await FinalizeExpiredAsync(submission, exercise);
            }
            else
            {
                submission.Answers = NormalizeAnswers(request.Answers);
                // Hết giờ trên máy học viên → FE tự nộp; nộp trong khoảng dung sai sau hạn vẫn tính là tự nộp
                submission.AutoSubmitted = submission.TimeLimitMinutes > 0 && DateTime.UtcNow >= Deadline(submission);
                Grade(submission, exercise);
                var result = await _context.PracticeSubmissions.ReplaceOneAsync(
                    s => s.Id == submission.Id && s.SubmittedAt == null, submission);
                if (result.ModifiedCount == 0)
                    submission = await FindMineAsync(courseId, submissionId, userId) ?? submission;
            }
        }

        var users = await LoadUsersAsync([submission.UserId]);
        return (true, null, MapDetail(submission, exercise, users));
    }

    public async Task<(bool Success, string? Error, List<PracticeSubmissionDto>? Items)> ListMineAsync(
        string courseId, string? kind, string userId, string role)
    {
        if (kind is not null && !PracticeKinds.IsValid(kind))
            return (false, "Loại bài tập không hợp lệ.", null);
        if (!await CanAccessCourseAsync(courseId, userId, role))
            return (false, "Bạn không có quyền truy cập khóa học này.", null);

        var filter = Builders<PracticeSubmission>.Filter.Where(s => s.CourseId == courseId && s.UserId == userId);
        if (kind is not null) filter &= Builders<PracticeSubmission>.Filter.Eq(s => s.Kind, kind);

        var items = await _context.PracticeSubmissions.Find(filter).SortByDescending(s => s.StartedAt).ToListAsync();
        await FinalizeExpiredAsync(items);

        var users = await LoadUsersAsync([userId]);
        return (true, null, items.Select(s => MapSummary(s, users)).ToList());
    }

    public async Task<(bool Success, string? Error, PracticeSubmissionDetailDto? Response)> GetMineAsync(
        string courseId, string submissionId, string userId)
    {
        var submission = await FindMineAsync(courseId, submissionId, userId);
        if (submission is null) return (false, "Không tìm thấy lượt làm bài.", null);

        var exercise = await FindExerciseAsync(submission.Kind, courseId, submission.ExerciseId);
        if (submission.SubmittedAt is null)
        {
            if (!IsExpired(submission) || exercise is null)
                return (false, "Bài chưa nộp — chưa xem được đáp án.", null);
            await FinalizeExpiredAsync(submission, exercise);
        }

        var users = await LoadUsersAsync([userId]);
        return (true, null, MapDetail(submission, exercise, users));
    }

    // ════════════════════ Giáo viên ════════════════════

    public async Task<List<PracticeSubmissionDto>> ListAdminAsync(string courseId, AdminPracticeSubmissionsQuery query)
    {
        // Chốt các lượt đã hết giờ mà học viên bỏ dở (đóng trình duyệt) để giáo viên thấy được
        var openTimed = await _context.PracticeSubmissions
            .Find(s => s.CourseId == courseId && s.SubmittedAt == null && s.TimeLimitMinutes > 0)
            .ToListAsync();
        await FinalizeExpiredAsync(openTimed);

        var builder = Builders<PracticeSubmission>.Filter;
        var filter = builder.Eq(s => s.CourseId, courseId) & builder.Ne(s => s.SubmittedAt, null);
        if (PracticeKinds.IsValid(query.Kind)) filter &= builder.Eq(s => s.Kind, query.Kind);
        if (!string.IsNullOrWhiteSpace(query.ExerciseId)) filter &= builder.Eq(s => s.ExerciseId, query.ExerciseId);
        if (query.Status == "pending") filter &= builder.Eq(s => s.ReviewedAt, null);
        else if (query.Status == "reviewed") filter &= builder.Ne(s => s.ReviewedAt, null);

        var items = await _context.PracticeSubmissions.Find(filter)
            .SortByDescending(s => s.SubmittedAt)
            .Limit(MaxAdminListSize)
            .ToListAsync();

        var users = await LoadUsersAsync(items.Select(s => s.UserId));
        var result = items.Select(s => MapSummary(s, users));

        var term = query.StudentSearch?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(term))
            result = result.Where(s => s.StudentName.ToLowerInvariant().Contains(term)
                || s.StudentEmail.ToLowerInvariant().Contains(term));
        return result.ToList();
    }

    public async Task<PracticeSubmissionDetailDto?> GetAdminAsync(string courseId, string submissionId)
    {
        if (!IsObjectId(submissionId)) return null;
        var submission = await _context.PracticeSubmissions
            .Find(s => s.Id == submissionId && s.CourseId == courseId)
            .FirstOrDefaultAsync();
        if (submission is null) return null;

        var exercise = await FindExerciseAsync(submission.Kind, courseId, submission.ExerciseId);
        if (submission.SubmittedAt is null)
        {
            if (!IsExpired(submission) || exercise is null) return null;
            await FinalizeExpiredAsync(submission, exercise);
        }

        var users = await LoadUsersAsync([submission.UserId]);
        return MapDetail(submission, exercise, users);
    }

    public async Task<(bool Success, string? Error, PracticeSubmissionDto? Response)> ReviewAsync(
        string courseId, string submissionId, string reviewerId, ReviewPracticeSubmissionRequest request)
    {
        if (!IsObjectId(submissionId)) return (false, "Không tìm thấy bài nộp.", null);
        var submission = await _context.PracticeSubmissions
            .Find(s => s.Id == submissionId && s.CourseId == courseId)
            .FirstOrDefaultAsync();
        if (submission is null) return (false, "Không tìm thấy bài nộp.", null);
        if (submission.SubmittedAt is null) return (false, "Học viên chưa nộp bài.", null);

        if (request.TeacherScore is double score && (double.IsNaN(score) || score < 0 || score > 10))
            return (false, "Điểm phải từ 0 đến 10.", null);
        var comment = request.TeacherComment?.Trim() ?? string.Empty;
        if (comment.Length > MaxCommentLength)
            return (false, $"Nhận xét tối đa {MaxCommentLength} ký tự.", null);

        var reviewer = await _context.Users.Find(u => u.Id == reviewerId).FirstOrDefaultAsync();
        var isUpdate = submission.ReviewedAt is not null;
        submission.TeacherScore = request.TeacherScore is double teacherScore ? Math.Round(teacherScore, 1) : null;
        submission.TeacherComment = comment;
        submission.ReviewedAt = DateTime.UtcNow;
        submission.ReviewedByName = string.IsNullOrWhiteSpace(reviewer?.FullName) ? reviewer?.Username : reviewer.FullName;

        await _context.PracticeSubmissions.UpdateOneAsync(x => x.Id == submission.Id,
            Builders<PracticeSubmission>.Update
                .Set(x => x.TeacherScore, submission.TeacherScore)
                .Set(x => x.TeacherComment, submission.TeacherComment)
                .Set(x => x.ReviewedAt, submission.ReviewedAt)
                .Set(x => x.ReviewedByName, submission.ReviewedByName));

        await NotifyReviewedAsync(submission, isUpdate);

        var users = await LoadUsersAsync([submission.UserId]);
        return (true, null, MapSummary(submission, users));
    }

    /// <summary>
    /// Báo real-time (SignalR) cho học viên: giáo viên vừa đánh giá / cập nhật đánh giá bài tập.
    /// Học viên không online thì không nhận được — vẫn thấy nhãn "đã nhận xét" khi mở lại bài.
    /// </summary>
    private async Task NotifyReviewedAsync(PracticeSubmission submission, bool isUpdate)
    {
        try
        {
            var courseName = await _context.Courses
                .Find(c => c.CourseId == submission.CourseId)
                .Project(c => c.Title)
                .FirstOrDefaultAsync();
            var teacher = string.IsNullOrWhiteSpace(submission.ReviewedByName) ? "Giáo viên" : $"Giáo viên {submission.ReviewedByName}";
            var score = (submission.TeacherScore ?? submission.AutoScore).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            var action = isUpdate ? "đã cập nhật nhận xét" : "đã nhận xét";
            var content = $"{teacher} {action} {PracticeKinds.Label(submission.Kind)} \"{submission.ExerciseTitle}\" — điểm {score}/10.";

            var notification = new StudentNotificationDto(
                ReviewedNotificationType,
                submission.ReviewedByName ?? "Giáo viên",
                content,
                submission.ReviewedAt ?? DateTime.UtcNow,
                CourseId: submission.CourseId,
                CourseName: courseName,
                PracticeKind: submission.Kind,
                ExerciseId: submission.ExerciseId,
                SubmissionId: submission.Id);

            await _hubContext.Clients.User(submission.UserId).SendAsync("ReceiveStudentNotification", notification);
        }
        catch (Exception ex)
        {
            // Lỗi gửi thông báo không được làm hỏng việc lưu đánh giá
            _logger.LogError(ex, "Gửi thông báo đánh giá bài tập thất bại. SubmissionId: {SubmissionId}", submission.Id);
        }
    }

    // ════════════════════ Chấm / chốt bài ════════════════════

    private static DateTime Deadline(PracticeSubmission s) => s.StartedAt.AddMinutes(s.TimeLimitMinutes);

    /// <summary>Đã quá hạn + thời gian dung sai → không nhận câu trả lời mới.</summary>
    private static bool IsExpired(PracticeSubmission s) =>
        s.TimeLimitMinutes > 0 && DateTime.UtcNow > Deadline(s).AddSeconds(PracticeKinds.SubmitGraceSeconds);

    /// <summary>Chấm theo câu hỏi hiện tại của bài; câu trả lời cho câu hỏi không còn tồn tại bị bỏ.</summary>
    private static void Grade(PracticeSubmission submission, ExerciseSnapshot exercise)
    {
        var picked = submission.Answers
            .GroupBy(a => a.QuestionId)
            .ToDictionary(g => g.Key, g => g.Last().SelectedOptionId);

        submission.Answers = exercise.Questions.Select(q =>
        {
            var selected = picked.GetValueOrDefault(q.QuestionId) ?? string.Empty;
            return new PracticeAnswer
            {
                QuestionId = q.QuestionId,
                SelectedOptionId = selected,
                IsCorrect = selected.Length > 0 && selected == q.CorrectOptionId
            };
        }).ToList();

        submission.TotalQuestions = exercise.Questions.Count;
        submission.CorrectCount = submission.Answers.Count(a => a.IsCorrect);
        submission.AutoScore = submission.TotalQuestions == 0
            ? 0
            : Math.Round(submission.CorrectCount * 10.0 / submission.TotalQuestions, 1);
        submission.ExerciseTitle = exercise.Title;
        submission.SubmittedAt ??= DateTime.UtcNow;
    }

    /// <summary>Tự nộp lượt đã hết giờ bằng bản nháp đã lưu.</summary>
    private async Task FinalizeExpiredAsync(PracticeSubmission submission, ExerciseSnapshot? exercise)
    {
        submission.AutoSubmitted = true;
        if (exercise is not null) Grade(submission, exercise);
        // Thời điểm nộp = hạn chót (không phải lúc phát hiện ra) cho đúng thực tế
        submission.SubmittedAt = Deadline(submission);
        await _context.PracticeSubmissions.ReplaceOneAsync(s => s.Id == submission.Id && s.SubmittedAt == null, submission);
    }

    private async Task FinalizeExpiredAsync(List<PracticeSubmission> items)
    {
        foreach (var s in items.Where(s => s.SubmittedAt is null && IsExpired(s)))
        {
            var exercise = await FindExerciseAsync(s.Kind, s.CourseId, s.ExerciseId);
            await FinalizeExpiredAsync(s, exercise);
        }
    }

    private static List<PracticeAnswer> NormalizeAnswers(List<PracticeAnswerItem>? answers) =>
        (answers ?? [])
            .Where(a => !string.IsNullOrWhiteSpace(a.QuestionId) && !string.IsNullOrWhiteSpace(a.SelectedOptionId))
            .GroupBy(a => a.QuestionId)
            .Select(g => new PracticeAnswer { QuestionId = g.Key, SelectedOptionId = g.Last().SelectedOptionId!.Trim() })
            .Take(500)
            .ToList();

    // ════════════════════ Truy vấn ════════════════════

    private async Task<ExerciseSnapshot?> FindExerciseAsync(string kind, string courseId, string exerciseId)
    {
        if (!IsObjectId(exerciseId)) return null;

        if (kind == PracticeKinds.Listening)
        {
            var x = await _context.ListeningExercises.Find(e => e.Id == exerciseId && e.CourseId == courseId).FirstOrDefaultAsync();
            return x is null ? null : new ExerciseSnapshot(x.Id, x.Title, x.IsPublished, x.TimeLimitMinutes, x.Questions, x.Transcript, x.Translation);
        }

        var collection = kind switch
        {
            StudyArticleKinds.Reading => _context.ReadingLessons,
            StudyArticleKinds.Grammar => _context.GrammarLessons,
            StudyArticleKinds.KanjiExercise => _context.KanjiExercises,
            _ => null
        };
        if (collection is null) return null;

        var a = await collection.Find(e => e.Id == exerciseId && e.CourseId == courseId).FirstOrDefaultAsync();
        return a is null ? null : new ExerciseSnapshot(a.Id, a.Title, a.IsPublished, a.TimeLimitMinutes, a.Questions, string.Empty, string.Empty);
    }

    private async Task<PracticeSubmission?> FindMineAsync(string courseId, string submissionId, string userId) =>
        !IsObjectId(submissionId)
            ? null
            : await _context.PracticeSubmissions
                .Find(s => s.Id == submissionId && s.CourseId == courseId && s.UserId == userId)
                .FirstOrDefaultAsync();

    private async Task<Dictionary<string, User>> LoadUsersAsync(IEnumerable<string> userIds)
    {
        var ids = userIds.Where(IsObjectId).Distinct().ToList();
        if (ids.Count == 0) return [];
        var users = await _context.Users.Find(u => ids.Contains(u.Id)).ToListAsync();
        return users.ToDictionary(u => u.Id);
    }

    private async Task<bool> CanAccessCourseAsync(string courseId, string userId, string role)
    {
        if (role == Roles.Admin) return true;
        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        return user?.EnrolledCourseIds.Contains(courseId) == true;
    }

    private static bool IsObjectId(string? id) => MongoDB.Bson.ObjectId.TryParse(id, out _);

    // ════════════════════ Map ════════════════════

    private static PracticeStartDto MapStart(PracticeSubmission s)
    {
        DateTime? expiresAt = s.TimeLimitMinutes > 0 ? Deadline(s) : null;
        var remaining = expiresAt is null ? -1 : Math.Max(0, (int)Math.Ceiling((expiresAt.Value - DateTime.UtcNow).TotalSeconds));
        return new PracticeStartDto(
            s.Id, s.Kind, s.ExerciseId, s.StartedAt, s.TimeLimitMinutes, expiresAt, remaining,
            s.Answers.Select(a => new PracticeAnswerItem(a.QuestionId, a.SelectedOptionId)).ToList());
    }

    private static PracticeSubmissionDto MapSummary(PracticeSubmission s, Dictionary<string, User> users)
    {
        var user = users.GetValueOrDefault(s.UserId);
        var name = string.IsNullOrWhiteSpace(user?.FullName) ? user?.Username ?? "(đã xóa)" : user.FullName;
        var submitted = s.SubmittedAt is not null;
        return new PracticeSubmissionDto(
            s.Id,
            s.CourseId,
            s.Kind,
            s.ExerciseId,
            s.ExerciseTitle,
            s.UserId,
            name,
            user?.Email ?? string.Empty,
            s.StartedAt,
            s.TimeLimitMinutes,
            s.SubmittedAt,
            s.AutoSubmitted,
            s.CorrectCount,
            s.TotalQuestions,
            s.AutoScore,
            s.TeacherScore,
            s.TeacherScore ?? s.AutoScore,
            s.TeacherComment,
            s.ReviewedAt,
            s.ReviewedByName,
            // Chưa nộp: không trả kết quả từng câu (đúng / sai)
            submitted
                ? s.Answers.Select(a => new PracticeAnswerDto(a.QuestionId, a.SelectedOptionId, a.IsCorrect)).ToList()
                : []);
    }

    private static PracticeSubmissionDetailDto MapDetail(
        PracticeSubmission s, ExerciseSnapshot? exercise, Dictionary<string, User> users) => new(
        MapSummary(s, users),
        exercise?.Questions.Select(PracticeService.MapQuestion).ToList() ?? [],
        exercise?.Transcript ?? string.Empty,
        exercise?.Translation ?? string.Empty);
}
