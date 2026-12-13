using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

/// <summary>
/// Job nền chạy mỗi ngày: xóa ảnh trong folder Cloudinary "lesson-content/" không còn nội dung bài học nào dùng
/// (dán ảnh rồi xóa khỏi nội dung, dán xong không lưu khóa học, hoặc khóa học / bài học đã bị xóa).
/// Ảnh minh họa của bài luyện nghe (ListeningExercise.ImageUrls), câu hỏi bài kiểm tra (QuizQuestion.ImageUrls)
/// và ảnh trong nội dung bài đọc hiểu / ngữ pháp (StudyArticle.Content) cũng được coi là đang dùng.
/// Chỉ xóa file cũ hơn <see cref="MinAge"/> để không đụng ảnh Admin đang soạn dở.
/// </summary>
public class LessonContentImageCleanupService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(7);
    private static readonly TimeSpan MinAge = TimeSpan.FromHours(24);

    private readonly IMongoDbContext _context;
    private readonly Cloudinary _cloudinary;
    private readonly ILogger<LessonContentImageCleanupService> _logger;

    public LessonContentImageCleanupService(
        IMongoDbContext context,
        Cloudinary cloudinary,
        ILogger<LessonContentImageCleanupService> logger)
    {
        _context = context;
        _cloudinary = cloudinary;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(InitialDelay, stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                try
                {
                    await CleanupAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Dọn ảnh nội dung bài học thất bại.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Ứng dụng dừng.
        }
    }

    private async Task CleanupAsync(CancellationToken ct)
    {
        // ── PublicId đang được nội dung bài học sử dụng ──
        var lessonLists = await _context.Courses
            .Find(FilterDefinition<Course>.Empty)
            .Project(c => c.Lessons)
            .ToListAsync(ct);

        var inUse = lessonLists
            .SelectMany(l => l ?? [])
            .SelectMany(l => LessonContentImageService.PublicIdInContentRegex.Matches(l.Content ?? string.Empty))
            .Select(m => $"{LessonContentImageService.CloudinaryFolder}/{m.Groups[1].Value.ToLowerInvariant()}")
            .ToHashSet();

        // Ảnh chèn trong nội dung bài đọc hiểu / ngữ pháp
        foreach (var articles in new[] { _context.ReadingLessons, _context.GrammarLessons })
        {
            var contents = await articles
                .Find(FilterDefinition<StudyArticle>.Empty)
                .Project(x => x.Content)
                .ToListAsync(ct);
            foreach (var m in contents.SelectMany(c => LessonContentImageService.PublicIdInContentRegex.Matches(c ?? string.Empty)))
                inUse.Add($"{LessonContentImageService.CloudinaryFolder}/{m.Groups[1].Value.ToLowerInvariant()}");
        }

        // Ảnh minh họa của bài luyện nghe cũng nằm trong folder lesson-content/
        var listeningImages = await _context.ListeningExercises
            .Find(FilterDefinition<ListeningExercise>.Empty)
            .Project(x => x.ImageUrls)
            .ToListAsync(ct);
        // ... và ảnh minh họa của câu hỏi bài kiểm tra
        var quizQuestions = await _context.Quizzes
            .Find(FilterDefinition<Quiz>.Empty)
            .Project(x => x.Questions)
            .ToListAsync(ct);
        var quizImages = quizQuestions.SelectMany(l => l ?? []).SelectMany(q => q.ImageUrls ?? []);

        foreach (var url in listeningImages.SelectMany(l => l ?? []).Concat(quizImages))
        {
            var publicId = LessonContentImageService.PublicIdFromUrl(url);
            if (publicId is not null) inUse.Add(publicId);
        }

        var cutoff = DateTime.UtcNow - MinAge;
        var orphans = new List<string>();
        string? cursor = null;

        do
        {
            ct.ThrowIfCancellationRequested();
            var result = await _cloudinary.ListResourcesAsync(new ListResourcesByPrefixParams
            {
                Prefix = $"{LessonContentImageService.CloudinaryFolder}/",
                Type = "upload",
                ResourceType = ResourceType.Image,
                MaxResults = 500,
                NextCursor = cursor
            }, ct);

            if (result.Error is not null)
            {
                _logger.LogWarning("Không liệt kê được ảnh nội dung bài học trên Cloudinary: {Error}", result.Error.Message);
                return;
            }

            foreach (var r in result.Resources ?? [])
            {
                if (inUse.Contains(r.PublicId.ToLowerInvariant())) continue;
                if (!DateTime.TryParse(r.CreatedAt, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var createdAt)
                    || createdAt > cutoff)
                    continue;
                orphans.Add(r.PublicId);
            }

            cursor = result.NextCursor;
        }
        while (!string.IsNullOrEmpty(cursor));

        // ── Xóa theo lô (Cloudinary cho tối đa 100 file / lần) ──
        var deleted = 0;
        foreach (var chunk in orphans.Chunk(100))
        {
            var res = await _cloudinary.DeleteResourcesAsync(new DelResParams
            {
                PublicIds = chunk.ToList(),
                ResourceType = ResourceType.Image,
                Type = "upload",
                Invalidate = true
            }, ct);

            if (res.Error is not null)
            {
                _logger.LogWarning("Xóa lô ảnh nội dung bài học mồ côi thất bại: {Error}", res.Error.Message);
                continue;
            }
            deleted += res.Deleted?.Count(d => d.Value == "deleted") ?? 0;
        }

        _logger.LogInformation("Dọn ảnh nội dung bài học: đã xóa {Count} file mồ côi.", deleted);
    }
}
