using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

/// <summary>
/// Xóa trên Cloudinary ảnh minh họa (bài luyện nghe, câu hỏi bài kiểm tra) không còn chỗ nào dùng.
/// Gọi SAU khi đã lưu / xóa dữ liệu để phép kiểm tra "còn dùng" phản ánh trạng thái mới.
/// </summary>
public interface IContentImageCleaner
{
    /// <summary>
    /// Chỉ xóa ảnh do hệ thống tải lên (folder lesson-content/) và không còn bài luyện nghe / câu hỏi bài kiểm tra /
    /// nội dung bài đọc hiểu, ngữ pháp nào dùng.
    /// Link ngoài bị bỏ qua. Lỗi chỉ ghi log — <see cref="LessonContentImageCleanupService"/> sẽ dọn lại sau.
    /// </summary>
    Task DeleteIfUnusedAsync(IEnumerable<string> urls);
}

public class ContentImageCleaner : IContentImageCleaner
{
    private readonly IMongoDbContext _context;
    private readonly Cloudinary _cloudinary;
    private readonly ILogger<ContentImageCleaner> _logger;

    public ContentImageCleaner(IMongoDbContext context, Cloudinary cloudinary, ILogger<ContentImageCleaner> logger)
    {
        _context = context;
        _cloudinary = cloudinary;
        _logger = logger;
    }

    public async Task DeleteIfUnusedAsync(IEnumerable<string> urls)
    {
        var candidates = urls
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => u.Trim())
            .Distinct()
            .Select(u => (Url: u, PublicId: LessonContentImageService.PublicIdFromUrl(u)))
            .Where(x => x.PublicId is not null)
            .ToList();
        if (candidates.Count == 0) return;

        try
        {
            var candidateUrls = candidates.Select(x => x.Url).ToList();

            var listeningUrls = await _context.ListeningExercises
                .Find(Builders<ListeningExercise>.Filter.AnyIn(x => x.ImageUrls, candidateUrls))
                .Project(x => x.ImageUrls)
                .ToListAsync();

            var quizQuestions = await _context.Quizzes
                .Find(Builders<Quiz>.Filter.ElemMatch(x => x.Questions,
                    Builders<QuizQuestion>.Filter.AnyIn(q => q.ImageUrls, candidateUrls)))
                .Project(x => x.Questions)
                .ToListAsync();

            var inUse = listeningUrls.SelectMany(l => l ?? [])
                .Concat(quizQuestions.SelectMany(l => l ?? []).SelectMany(q => q.ImageUrls ?? []))
                .Select(LessonContentImageService.PublicIdFromUrl)
                .Where(id => id is not null)
                .ToHashSet();

            // Ảnh cũng có thể đang được chèn trong nội dung bài đọc hiểu / ngữ pháp
            var candidateGuids = candidates
                .Select(x => x.PublicId![(LessonContentImageService.CloudinaryFolder.Length + 1)..])
                .Distinct()
                .ToList();
            var contentFilter = Builders<StudyArticle>.Filter.Or(candidateGuids.Select(g =>
                Builders<StudyArticle>.Filter.Regex(x => x.Content, new MongoDB.Bson.BsonRegularExpression(g, "i"))));
            foreach (var articles in new[] { _context.ReadingLessons, _context.GrammarLessons })
            {
                var contents = await articles.Find(contentFilter).Project(x => x.Content).ToListAsync();
                foreach (var m in contents.SelectMany(c => LessonContentImageService.PublicIdInContentRegex.Matches(c ?? string.Empty)))
                    inUse.Add($"{LessonContentImageService.CloudinaryFolder}/{m.Groups[1].Value.ToLowerInvariant()}");
            }

            var publicIds = candidates
                .Select(x => x.PublicId!)
                .Where(id => !inUse.Contains(id))
                .Distinct()
                .ToList();
            if (publicIds.Count == 0) return;

            foreach (var chunk in publicIds.Chunk(100))
            {
                var res = await _cloudinary.DeleteResourcesAsync(new DelResParams
                {
                    PublicIds = chunk.ToList(),
                    ResourceType = ResourceType.Image,
                    Type = "upload",
                    Invalidate = true
                });
                if (res.Error is not null)
                    _logger.LogWarning("Không xóa được ảnh minh họa trên Cloudinary: {Error}", res.Error.Message);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không xóa được ảnh minh họa trên Cloudinary.");
        }
    }
}
