using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IQuizService
{
    // Admin
    Task<(bool Success, string? Error, QuizAdminDto? Response)> CreateQuizAsync(string courseId, CreateQuizRequest request);
    Task<List<QuizSummaryAdminDto>> ListAdminQuizzesAsync(string courseId);
    Task<QuizAdminDto?> GetAdminQuizAsync(string courseId, string quizId);
    Task<(bool Success, string? Error, QuizAdminDto? Response)> UpdateQuizAsync(string courseId, string quizId, UpdateQuizRequest request);
    Task<(bool Success, string? Error)> DeleteQuizAsync(string courseId, string quizId);

    // Student
    Task<(bool Success, string? Error, List<QuizSummaryStudentDto>? Quizzes)> ListStudentQuizzesAsync(string courseId, string userId, string role);
    Task<(bool Success, string? Error, QuizTakeDto? Take)> StartAttemptAsync(string courseId, string quizId, string userId);
    Task<(bool Success, string? Error, QuizTakeDto? Take)> GetInProgressAttemptAsync(string courseId, string quizId, string attemptId, string userId);
    Task<(bool Success, string? Error, QuizResultDto? Result)> SubmitAttemptAsync(string courseId, string quizId, string attemptId, string userId, SubmitQuizRequest request);
    Task<(bool Success, string? Error, QuizResultDto? Result)> GetAttemptResultAsync(string courseId, string quizId, string attemptId, string userId, string role);
    Task<(bool Success, string? Error, List<QuizAttemptSummaryDto>? Attempts)> GetMyAttemptsAsync(string courseId, string quizId, string userId);

    /// <summary>Học viên: toàn bộ lịch sử đã nộp trong khóa học.</summary>
    Task<(bool Success, string? Error, List<QuizAttemptHistoryItemDto>? Items)> GetStudentCourseHistoryAsync(string courseId, string userId);

    /// <summary>Admin: lịch sử mọi khóa của một học viên.</summary>
    Task<List<QuizAttemptHistoryItemDto>> GetAdminStudentHistoryAsync(string studentUserId);

    /// <summary>Admin: lịch sử theo khóa, lọc ngày / bài / tên học viên.</summary>
    Task<(bool Success, string? Error, List<QuizAttemptHistoryItemDto>? Items)> GetAdminCourseAttemptsAsync(
        string courseId, DateTime? dateFrom, DateTime? dateTo, string? quizId, string? studentSearch);
}

public class QuizService : IQuizService
{
    private const int MaxQuestionImages = 10;

    private readonly IMongoDbContext _context;
    private readonly IContentImageCleaner _imageCleaner;

    public QuizService(IMongoDbContext context, IContentImageCleaner imageCleaner)
    {
        _context = context;
        _imageCleaner = imageCleaner;
    }

    private static IEnumerable<string> ImagesOf(Quiz quiz) =>
        quiz.Questions.SelectMany(q => q.ImageUrls ?? []);

    public async Task<(bool Success, string? Error, QuizAdminDto? Response)> CreateQuizAsync(
        string courseId, CreateQuizRequest request)
    {
        if (!await CourseExistsAsync(courseId))
            return (false, "Không tìm thấy khóa học.", null);

        var validationError = ValidateQuizPayload(request.QuizType, request.TimeLimitMinutes, request.PassingScorePercent, request.Questions);
        if (validationError is not null)
            return (false, validationError, null);

        var quiz = new Quiz
        {
            CourseId = courseId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            QuizType = request.QuizType,
            TimeLimitMinutes = request.TimeLimitMinutes,
            PassingScorePercent = request.PassingScorePercent,
            Order = request.Order,
            IsPublished = request.IsPublished,
            Questions = MapQuestions(request.Questions),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _context.Quizzes.InsertOneAsync(quiz);
        return (true, null, MapAdminDto(quiz));
    }

    public async Task<List<QuizSummaryAdminDto>> ListAdminQuizzesAsync(string courseId)
    {
        var quizzes = await _context.Quizzes
            .Find(q => q.CourseId == courseId)
            .SortBy(q => q.Order)
            .ThenBy(q => q.CreatedAt)
            .ToListAsync();

        return quizzes.Select(MapSummaryAdminDto).ToList();
    }

    public async Task<QuizAdminDto?> GetAdminQuizAsync(string courseId, string quizId)
    {
        var quiz = await FindQuizAsync(courseId, quizId);
        return quiz is null ? null : MapAdminDto(quiz);
    }

    public async Task<(bool Success, string? Error, QuizAdminDto? Response)> UpdateQuizAsync(
        string courseId, string quizId, UpdateQuizRequest request)
    {
        var quiz = await FindQuizAsync(courseId, quizId);
        if (quiz is null)
            return (false, "Không tìm thấy bài kiểm tra.", null);

        var validationError = ValidateQuizPayload(request.QuizType, request.TimeLimitMinutes, request.PassingScorePercent, request.Questions);
        if (validationError is not null)
            return (false, validationError, null);

        quiz.Title = request.Title.Trim();
        quiz.Description = request.Description?.Trim() ?? string.Empty;
        quiz.QuizType = request.QuizType;
        quiz.TimeLimitMinutes = request.TimeLimitMinutes;
        quiz.PassingScorePercent = request.PassingScorePercent;
        quiz.Order = request.Order;
        quiz.IsPublished = request.IsPublished;
        var oldImages = ImagesOf(quiz).ToList();
        quiz.Questions = MapQuestions(request.Questions);
        quiz.UpdatedAt = DateTime.UtcNow;

        await _context.Quizzes.ReplaceOneAsync(q => q.Id == quiz.Id, quiz);

        // Ảnh bị gỡ khỏi đề → xóa luôn file trên Cloudinary (chỉ sau khi lưu thành công)
        await _imageCleaner.DeleteIfUnusedAsync(oldImages.Except(ImagesOf(quiz)));
        return (true, null, MapAdminDto(quiz));
    }

    public async Task<(bool Success, string? Error)> DeleteQuizAsync(string courseId, string quizId)
    {
        var deleted = await _context.Quizzes.FindOneAndDeleteAsync(q => q.Id == quizId && q.CourseId == courseId);
        if (deleted is null)
            return (false, "Không tìm thấy bài kiểm tra.");

        await _context.QuizAttempts.DeleteManyAsync(a => a.QuizId == quizId);
        await _imageCleaner.DeleteIfUnusedAsync(ImagesOf(deleted));
        return (true, null);
    }

    public async Task<(bool Success, string? Error, List<QuizSummaryStudentDto>? Quizzes)> ListStudentQuizzesAsync(
        string courseId, string userId, string role)
    {
        if (!await CanAccessCourseAsync(courseId, userId, role))
            return (false, "Bạn không có quyền truy cập khóa học này.", null);

        var quizzes = await _context.Quizzes
            .Find(q => q.CourseId == courseId && q.IsPublished)
            .SortBy(q => q.Order)
            .ThenBy(q => q.CreatedAt)
            .ToListAsync();

        var quizIds = quizzes.Select(q => q.Id).ToList();
        var attempts = await _context.QuizAttempts
            .Find(a => a.UserId == userId && quizIds.Contains(a.QuizId))
            .ToListAsync();

        var latestByQuiz = attempts
            .GroupBy(a => a.QuizId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(a => a.StartedAt).First());

        var result = quizzes.Select(q =>
        {
            QuizAttemptSummaryDto? latest = null;
            if (latestByQuiz.TryGetValue(q.Id, out var attempt))
                latest = MapAttemptSummary(attempt);

            return new QuizSummaryStudentDto(
                q.Id,
                q.CourseId,
                q.Title,
                q.Description,
                q.QuizType,
                q.TimeLimitMinutes,
                q.PassingScorePercent,
                q.Order,
                q.Questions.Count,
                latest);
        }).ToList();

        return (true, null, result);
    }

    public async Task<(bool Success, string? Error, QuizTakeDto? Take)> StartAttemptAsync(
        string courseId, string quizId, string userId)
    {
        if (!await CanAccessCourseAsync(courseId, userId, Roles.Student))
            return (false, "Bạn không có quyền làm bài kiểm tra này.", null);

        var quiz = await FindQuizAsync(courseId, quizId);
        if (quiz is null || !quiz.IsPublished)
            return (false, "Bài kiểm tra không tồn tại hoặc chưa được công bố.", null);

        if (quiz.Questions.Count == 0)
            return (false, "Bài kiểm tra chưa có câu hỏi.", null);

        // Tiếp tục attempt đang làm nếu còn hạn
        var existing = await _context.QuizAttempts
            .Find(a => a.QuizId == quizId && a.UserId == userId && a.Status == QuizAttemptStatuses.InProgress)
            .SortByDescending(a => a.StartedAt)
            .FirstOrDefaultAsync();

        if (existing is not null)
        {
            if (IsTimedOut(existing))
            {
                await AutoSubmitTimedOutAsync(existing, quiz);
            }
            else
            {
                return (true, null, MapTakeDto(quiz, existing));
            }
        }

        var attempt = new QuizAttempt
        {
            QuizId = quiz.Id,
            CourseId = courseId,
            UserId = userId,
            StartedAt = DateTime.UtcNow,
            TimeLimitMinutes = quiz.TimeLimitMinutes,
            Status = QuizAttemptStatuses.InProgress,
            MaxScore = quiz.Questions.Sum(q => q.Points)
        };

        await _context.QuizAttempts.InsertOneAsync(attempt);
        return (true, null, MapTakeDto(quiz, attempt));
    }

    public async Task<(bool Success, string? Error, QuizTakeDto? Take)> GetInProgressAttemptAsync(
        string courseId, string quizId, string attemptId, string userId)
    {
        var quiz = await FindQuizAsync(courseId, quizId);
        if (quiz is null)
            return (false, "Không tìm thấy bài kiểm tra.", null);

        var attempt = await _context.QuizAttempts
            .Find(a => a.Id == attemptId && a.QuizId == quizId && a.UserId == userId)
            .FirstOrDefaultAsync();

        if (attempt is null)
            return (false, "Không tìm thấy lượt làm bài.", null);

        if (attempt.Status != QuizAttemptStatuses.InProgress)
            return (false, "Lượt làm bài đã kết thúc.", null);

        if (IsTimedOut(attempt))
        {
            await AutoSubmitTimedOutAsync(attempt, quiz);
            return (false, "Hết thời gian làm bài.", null);
        }

        return (true, null, MapTakeDto(quiz, attempt));
    }

    public async Task<(bool Success, string? Error, QuizResultDto? Result)> SubmitAttemptAsync(
        string courseId, string quizId, string attemptId, string userId, SubmitQuizRequest request)
    {
        var quiz = await FindQuizAsync(courseId, quizId);
        if (quiz is null)
            return (false, "Không tìm thấy bài kiểm tra.", null);

        var attempt = await _context.QuizAttempts
            .Find(a => a.Id == attemptId && a.QuizId == quizId && a.UserId == userId)
            .FirstOrDefaultAsync();

        if (attempt is null)
            return (false, "Không tìm thấy lượt làm bài.", null);

        if (attempt.Status != QuizAttemptStatuses.InProgress)
            return (false, "Lượt làm bài đã được nộp.", null);

        var timedOut = IsTimedOut(attempt);
        GradeAttempt(quiz, attempt, request.Answers ?? [], timedOut);

        await _context.QuizAttempts.ReplaceOneAsync(a => a.Id == attempt.Id, attempt);
        return (true, null, MapResultDto(quiz, attempt));
    }

    public async Task<(bool Success, string? Error, QuizResultDto? Result)> GetAttemptResultAsync(
        string courseId, string quizId, string attemptId, string userId, string role)
    {
        var quiz = await FindQuizAsync(courseId, quizId);
        if (quiz is null)
            return (false, "Không tìm thấy bài kiểm tra.", null);

        var attempt = await _context.QuizAttempts
            .Find(a => a.Id == attemptId && a.QuizId == quizId)
            .FirstOrDefaultAsync();

        if (attempt is null)
            return (false, "Không tìm thấy lượt làm bài.", null);

        if (role != Roles.Admin && attempt.UserId != userId)
            return (false, "Bạn không có quyền xem kết quả này.", null);

        if (attempt.Status == QuizAttemptStatuses.InProgress)
        {
            if (IsTimedOut(attempt))
            {
                await AutoSubmitTimedOutAsync(attempt, quiz);
            }
            else
            {
                return (false, "Bài chưa được nộp.", null);
            }
        }

        return (true, null, MapResultDto(quiz, attempt));
    }

    public async Task<(bool Success, string? Error, List<QuizAttemptSummaryDto>? Attempts)> GetMyAttemptsAsync(
        string courseId, string quizId, string userId)
    {
        if (!await CanAccessCourseAsync(courseId, userId, Roles.Student))
            return (false, "Bạn không có quyền truy cập.", null);

        var attempts = await _context.QuizAttempts
            .Find(a => a.QuizId == quizId && a.UserId == userId && a.CourseId == courseId)
            .SortByDescending(a => a.StartedAt)
            .ToListAsync();

        return (true, null, attempts.Select(MapAttemptSummary).ToList());
    }

    public async Task<(bool Success, string? Error, List<QuizAttemptHistoryItemDto>? Items)> GetStudentCourseHistoryAsync(
        string courseId, string userId)
    {
        if (!await CanAccessCourseAsync(courseId, userId, Roles.Student))
            return (false, "Bạn không có quyền truy cập.", null);

        var attempts = await _context.QuizAttempts
            .Find(a => a.CourseId == courseId
                && a.UserId == userId
                && (a.Status == QuizAttemptStatuses.Submitted || a.Status == QuizAttemptStatuses.TimedOut))
            .SortByDescending(a => a.SubmittedAt)
            .ThenByDescending(a => a.StartedAt)
            .ToListAsync();

        var items = await MapHistoryItemsAsync(attempts);
        return (true, null, items);
    }

    public async Task<List<QuizAttemptHistoryItemDto>> GetAdminStudentHistoryAsync(string studentUserId)
    {
        var attempts = await _context.QuizAttempts
            .Find(a => a.UserId == studentUserId
                && (a.Status == QuizAttemptStatuses.Submitted || a.Status == QuizAttemptStatuses.TimedOut))
            .SortByDescending(a => a.SubmittedAt)
            .ThenByDescending(a => a.StartedAt)
            .ToListAsync();

        return await MapHistoryItemsAsync(attempts);
    }

    public async Task<(bool Success, string? Error, List<QuizAttemptHistoryItemDto>? Items)> GetAdminCourseAttemptsAsync(
        string courseId, DateTime? dateFrom, DateTime? dateTo, string? quizId, string? studentSearch)
    {
        if (!await CourseExistsAsync(courseId))
            return (false, "Không tìm thấy khóa học.", null);

        var filter = Builders<QuizAttempt>.Filter.Eq(a => a.CourseId, courseId)
            & Builders<QuizAttempt>.Filter.In(a => a.Status,
                [QuizAttemptStatuses.Submitted, QuizAttemptStatuses.TimedOut]);

        if (!string.IsNullOrWhiteSpace(quizId))
            filter &= Builders<QuizAttempt>.Filter.Eq(a => a.QuizId, quizId.Trim());

        // Lọc theo ngày nộp (UTC): dateFrom/dateTo là ngày lịch (không gồm giờ)
        if (dateFrom.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(dateFrom.Value.Date, DateTimeKind.Utc);
            filter &= Builders<QuizAttempt>.Filter.Gte(a => a.SubmittedAt, fromUtc);
        }

        if (dateTo.HasValue)
        {
            var toExclusive = DateTime.SpecifyKind(dateTo.Value.Date.AddDays(1), DateTimeKind.Utc);
            filter &= Builders<QuizAttempt>.Filter.Lt(a => a.SubmittedAt, toExclusive);
        }

        var attempts = await _context.QuizAttempts
            .Find(filter)
            .SortByDescending(a => a.SubmittedAt)
            .ThenByDescending(a => a.StartedAt)
            .ToListAsync();

        var items = await MapHistoryItemsAsync(attempts);

        if (!string.IsNullOrWhiteSpace(studentSearch))
        {
            var term = studentSearch.Trim().ToLowerInvariant();
            items = items
                .Where(i =>
                    (i.UserFullName?.ToLowerInvariant().Contains(term) ?? false)
                    || (i.Username?.ToLowerInvariant().Contains(term) ?? false))
                .ToList();
        }

        return (true, null, items);
    }

    private async Task<List<QuizAttemptHistoryItemDto>> MapHistoryItemsAsync(List<QuizAttempt> attempts)
    {
        if (attempts.Count == 0) return [];

        var quizIds = attempts.Select(a => a.QuizId).Distinct().ToList();
        var userIds = attempts.Select(a => a.UserId).Distinct().ToList();
        var courseIds = attempts.Select(a => a.CourseId).Distinct().ToList();

        var quizzes = await _context.Quizzes.Find(q => quizIds.Contains(q.Id)).ToListAsync();
        var users = await _context.Users.Find(u => userIds.Contains(u.Id)).ToListAsync();
        var courses = await _context.Courses.Find(c => courseIds.Contains(c.CourseId)).ToListAsync();

        var quizMap = quizzes.ToDictionary(q => q.Id);
        var userMap = users.ToDictionary(u => u.Id);
        var courseMap = courses.ToDictionary(c => c.CourseId);

        return attempts.Select(a =>
        {
            quizMap.TryGetValue(a.QuizId, out var quiz);
            userMap.TryGetValue(a.UserId, out var user);
            courseMap.TryGetValue(a.CourseId, out var course);

            return new QuizAttemptHistoryItemDto(
                a.Id,
                a.QuizId,
                quiz?.Title ?? "(Đã xóa)",
                a.CourseId,
                course?.Title,
                quiz?.QuizType ?? string.Empty,
                a.UserId,
                user?.FullName,
                user?.Username,
                a.Status,
                a.StartedAt,
                a.SubmittedAt,
                a.Score,
                a.MaxScore,
                a.Percentage,
                a.IsPassed);
        }).ToList();
    }

    // ── Helpers ──

    private async Task<bool> CourseExistsAsync(string courseId) =>
        await _context.Courses.Find(c => c.CourseId == courseId).AnyAsync();

    private async Task<Quiz?> FindQuizAsync(string courseId, string quizId) =>
        await _context.Quizzes.Find(q => q.Id == quizId && q.CourseId == courseId).FirstOrDefaultAsync();

    private async Task<bool> CanAccessCourseAsync(string courseId, string userId, string role)
    {
        if (role == Roles.Admin) return true;

        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        return user?.EnrolledCourseIds.Contains(courseId) == true;
    }

    private static bool IsTimedOut(QuizAttempt attempt)
    {
        if (attempt.TimeLimitMinutes <= 0) return false;
        return DateTime.UtcNow >= attempt.StartedAt.AddMinutes(attempt.TimeLimitMinutes);
    }

    private async Task<QuizAttempt> AutoSubmitTimedOutAsync(QuizAttempt attempt, Quiz quiz)
    {
        GradeAttempt(quiz, attempt, attempt.Answers.Select(a =>
            new SubmitQuizAnswerItem(a.QuestionId, a.SelectedOptionId, a.TextAnswer)).ToList(), timedOut: true);
        await _context.QuizAttempts.ReplaceOneAsync(a => a.Id == attempt.Id, attempt);
        return attempt;
    }

    private static void GradeAttempt(
        Quiz quiz,
        QuizAttempt attempt,
        List<SubmitQuizAnswerItem> submitted,
        bool timedOut)
    {
        var answerMap = submitted
            .GroupBy(a => a.QuestionId)
            .ToDictionary(g => g.Key, g => g.Last());

        var graded = new List<QuizAnswer>();
        double score = 0;
        double maxScore = 0;

        foreach (var question in quiz.Questions.OrderBy(q => q.Order))
        {
            maxScore += question.Points;
            answerMap.TryGetValue(question.QuestionId, out var submittedAnswer);

            var selectedOptionId = submittedAnswer?.SelectedOptionId;
            var textAnswer = submittedAnswer?.TextAnswer?.Trim();
            var isCorrect = false;

            if (question.IsWriting)
            {
                var expected = NormalizeText(question.CorrectTextAnswer);
                var actual = NormalizeText(textAnswer);
                isCorrect = !string.IsNullOrEmpty(expected) && expected == actual;
            }
            else
            {
                isCorrect = !string.IsNullOrEmpty(question.CorrectOptionId)
                    && question.CorrectOptionId == selectedOptionId;
            }

            var pointsEarned = isCorrect ? question.Points : 0;
            score += pointsEarned;

            graded.Add(new QuizAnswer
            {
                QuestionId = question.QuestionId,
                SelectedOptionId = selectedOptionId,
                TextAnswer = textAnswer,
                IsCorrect = isCorrect,
                PointsEarned = pointsEarned
            });
        }

        attempt.Answers = graded;
        attempt.Score = score;
        attempt.MaxScore = maxScore;
        attempt.Percentage = maxScore > 0 ? Math.Round(score * 100.0 / maxScore, 1) : 0;
        attempt.IsPassed = attempt.Percentage >= quiz.PassingScorePercent;
        attempt.SubmittedAt = DateTime.UtcNow;
        attempt.Status = timedOut ? QuizAttemptStatuses.TimedOut : QuizAttemptStatuses.Submitted;
    }

    private static string NormalizeText(string? value) =>
        (value ?? string.Empty).Trim().ToLowerInvariant();

    private static string? ValidateQuizPayload(
        string quizType,
        int timeLimitMinutes,
        int passingScorePercent,
        List<UpsertQuizQuestionRequest>? questions)
    {
        if (string.IsNullOrWhiteSpace(quizType) || !QuizTypes.All.Contains(quizType))
            return "Loại bài kiểm tra không hợp lệ.";

        if (timeLimitMinutes < 0)
            return "Thời gian làm bài không hợp lệ.";

        if (passingScorePercent < 0 || passingScorePercent > 100)
            return "Điểm đạt phải từ 0 đến 100.";

        if (questions is null || questions.Count == 0)
            return "Bài kiểm tra cần ít nhất một câu hỏi.";

        foreach (var q in questions)
        {
            if (string.IsNullOrWhiteSpace(q.Content))
                return "Nội dung câu hỏi không được để trống.";

            if (q.Points < 1)
                return "Điểm mỗi câu phải >= 1.";

            var images = q.ImageUrls ?? [];
            if (images.Count > MaxQuestionImages)
                return $"Mỗi câu hỏi tối đa {MaxQuestionImages} ảnh.";
            foreach (var url in images)
            {
                if (string.IsNullOrWhiteSpace(url)
                    || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var imageUri)
                    || (imageUri.Scheme != Uri.UriSchemeHttp && imageUri.Scheme != Uri.UriSchemeHttps))
                    return "Link ảnh không hợp lệ (phải bắt đầu bằng http:// hoặc https://).";
            }

            if (q.IsWriting)
            {
                if (string.IsNullOrWhiteSpace(q.CorrectTextAnswer))
                    return "Câu viết cần có đáp án đúng.";
            }
            else
            {
                if (q.Options is null || q.Options.Count < 2)
                    return "Câu trắc nghiệm cần ít nhất 2 lựa chọn.";

                if (string.IsNullOrWhiteSpace(q.CorrectOptionId)
                    && q.Options.All(o => string.IsNullOrWhiteSpace(o.OptionId)))
                {
                    // CorrectOptionId có thể trỏ tới OptionId mới — kiểm tra sau map; tạm chấp nhận index-based via OptionId
                }

                if (string.IsNullOrWhiteSpace(q.CorrectOptionId))
                {
                    // Cho phép CorrectOptionId = temp id từ client khớp với option OptionId
                    return "Mỗi câu trắc nghiệm cần chọn đáp án đúng.";
                }

                var optionIds = q.Options
                    .Select(o => o.OptionId)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .ToHashSet();

                // Nếu CorrectOptionId chưa có trong list (option mới chưa có id), client phải gửi CorrectOptionId = OptionId tạm
                if (optionIds.Count > 0 && !optionIds.Contains(q.CorrectOptionId) && q.Options.All(o => !string.IsNullOrWhiteSpace(o.OptionId)))
                    return "Đáp án đúng phải thuộc một trong các lựa chọn.";
            }

            if (quizType == QuizTypes.Listening && string.IsNullOrWhiteSpace(q.AudioUrl))
                return "Câu nghe cần có URL audio/video.";
        }

        return null;
    }

    private static List<QuizQuestion> MapQuestions(List<UpsertQuizQuestionRequest> requests)
    {
        return requests
            .Select((q, index) =>
            {
                var options = (q.Options ?? [])
                    .Select(o => new QuizOption
                    {
                        OptionId = string.IsNullOrWhiteSpace(o.OptionId) ? Guid.NewGuid().ToString() : o.OptionId!,
                        Text = o.Text.Trim()
                    })
                    .ToList();

                string? correctOptionId = q.CorrectOptionId;
                if (!q.IsWriting && !string.IsNullOrWhiteSpace(correctOptionId))
                {
                    // Nếu client gửi index dạng "__idx_0" — không dùng; yêu cầu OptionId
                    if (options.All(o => o.OptionId != correctOptionId))
                    {
                        // Thử map: nếu CorrectOptionId là text khớp option cũ — bỏ qua
                    }
                }

                return new QuizQuestion
                {
                    QuestionId = string.IsNullOrWhiteSpace(q.QuestionId) ? Guid.NewGuid().ToString() : q.QuestionId!,
                    Content = q.Content.Trim(),
                    AudioUrl = string.IsNullOrWhiteSpace(q.AudioUrl) ? null : q.AudioUrl.Trim(),
                    Passage = string.IsNullOrWhiteSpace(q.Passage) ? null : q.Passage.Trim(),
                    ImageUrls = (q.ImageUrls ?? []).Select(u => u.Trim()).Distinct().ToList(),
                    IsWriting = q.IsWriting,
                    Options = q.IsWriting ? [] : options,
                    CorrectOptionId = q.IsWriting ? null : correctOptionId,
                    CorrectTextAnswer = q.IsWriting ? q.CorrectTextAnswer?.Trim() : null,
                    Points = q.Points < 1 ? 1 : q.Points,
                    Order = q.Order > 0 ? q.Order : index + 1
                };
            })
            .OrderBy(q => q.Order)
            .ToList();
    }

    private static QuizAdminDto MapAdminDto(Quiz quiz) => new(
        quiz.Id,
        quiz.CourseId,
        quiz.Title,
        quiz.Description,
        quiz.QuizType,
        quiz.TimeLimitMinutes,
        quiz.PassingScorePercent,
        quiz.Order,
        quiz.IsPublished,
        quiz.Questions.Count,
        quiz.Questions.OrderBy(q => q.Order).Select(MapQuestionAdminDto).ToList(),
        quiz.CreatedAt,
        quiz.UpdatedAt);

    private static QuizSummaryAdminDto MapSummaryAdminDto(Quiz quiz) => new(
        quiz.Id,
        quiz.CourseId,
        quiz.Title,
        quiz.Description,
        quiz.QuizType,
        quiz.TimeLimitMinutes,
        quiz.PassingScorePercent,
        quiz.Order,
        quiz.IsPublished,
        quiz.Questions.Count,
        quiz.UpdatedAt);

    private static QuizQuestionAdminDto MapQuestionAdminDto(QuizQuestion q) => new(
        q.QuestionId,
        q.Content,
        q.AudioUrl,
        q.Passage,
        q.IsWriting,
        q.Options.Select(o => new QuizOptionDto(o.OptionId, o.Text)).ToList(),
        q.CorrectOptionId,
        q.CorrectTextAnswer,
        q.Points,
        q.Order,
        q.ImageUrls ?? []);

    private static QuizTakeDto MapTakeDto(Quiz quiz, QuizAttempt attempt)
    {
        DateTime? expiresAt = attempt.TimeLimitMinutes > 0
            ? attempt.StartedAt.AddMinutes(attempt.TimeLimitMinutes)
            : null;

        var remaining = expiresAt.HasValue
            ? Math.Max(0, (int)(expiresAt.Value - DateTime.UtcNow).TotalSeconds)
            : int.MaxValue;

        var questions = quiz.Questions
            .OrderBy(q => q.Order)
            .Select(q => new QuizQuestionStudentDto(
                q.QuestionId,
                q.Content,
                q.AudioUrl,
                q.Passage,
                q.IsWriting,
                q.Options.Select(o => new QuizOptionDto(o.OptionId, o.Text)).ToList(),
                q.Points,
                q.Order,
                q.ImageUrls ?? []))
            .ToList();

        return new QuizTakeDto(
            attempt.Id,
            quiz.Id,
            quiz.CourseId,
            quiz.Title,
            quiz.Description,
            quiz.QuizType,
            quiz.TimeLimitMinutes,
            quiz.PassingScorePercent,
            attempt.StartedAt,
            expiresAt,
            remaining == int.MaxValue ? -1 : remaining,
            questions);
    }

    private static QuizResultDto MapResultDto(Quiz quiz, QuizAttempt attempt)
    {
        var answerLookup = attempt.Answers.ToDictionary(a => a.QuestionId);

        var answers = quiz.Questions
            .OrderBy(q => q.Order)
            .Select(q =>
            {
                answerLookup.TryGetValue(q.QuestionId, out var ans);
                return new QuizAnswerResultDto(
                    q.QuestionId,
                    q.Content,
                    q.AudioUrl,
                    q.Passage,
                    q.IsWriting,
                    q.Options.Select(o => new QuizOptionDto(o.OptionId, o.Text)).ToList(),
                    ans?.SelectedOptionId,
                    ans?.TextAnswer,
                    q.CorrectOptionId,
                    q.CorrectTextAnswer,
                    ans?.IsCorrect ?? false,
                    ans?.PointsEarned ?? 0,
                    q.Points,
                    q.Order,
                    q.ImageUrls ?? []);
            })
            .ToList();

        return new QuizResultDto(
            attempt.Id,
            quiz.Id,
            quiz.CourseId,
            quiz.Title,
            quiz.QuizType,
            attempt.Status,
            attempt.StartedAt,
            attempt.SubmittedAt,
            attempt.TimeLimitMinutes,
            attempt.Score,
            attempt.MaxScore,
            attempt.Percentage,
            attempt.IsPassed,
            quiz.PassingScorePercent,
            answers);
    }

    private static QuizAttemptSummaryDto MapAttemptSummary(QuizAttempt a) => new(
        a.Id,
        a.Status,
        a.StartedAt,
        a.SubmittedAt,
        a.Percentage,
        a.IsPassed);
}
