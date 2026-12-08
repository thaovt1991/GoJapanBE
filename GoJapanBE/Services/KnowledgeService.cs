using System.Text.RegularExpressions;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IKnowledgeService
{
    Task<KnowledgePostPageDto> GetPostsAsync(string? search, int page, int pageSize);
    Task<KnowledgePostDto?> GetPostAsync(string id);
    Task<(bool Success, string? Error, KnowledgePostDto? Post)> CreatePostAsync(
        SaveKnowledgePostRequest request, string authorId, string authorName);
    Task<(bool Success, string? Error, KnowledgePostDto? Post)> UpdatePostAsync(
        string id, SaveKnowledgePostRequest request);
    Task<(bool Success, string? Error)> DeletePostAsync(string id);
    Task<(bool Success, string? Error, KnowledgeMediaDto? Media)> UploadMediaAsync(IFormFile file);
    Task<(bool Success, string? Error)> DeleteUploadedMediaAsync(string publicId, string type);

    Task<List<KnowledgeCommentDto>?> GetCommentsAsync(string postId);
    Task<(bool Success, string? Error, KnowledgeCommentDto? Comment)> AddCommentAsync(
        string postId, string userId, string role, string content);
    Task<(bool Success, string? Error, int StatusCode)> DeleteCommentAsync(
        string postId, string commentId, string userId, bool isAdmin);
}

public class KnowledgeService : IKnowledgeService
{
    /// <summary>Folder Cloudinary chứa media bài viết — dùng chung với job dọn file mồ côi.</summary>
    public const string CloudinaryFolder = "knowledge";
    private const int MaxCommentLength = 2000;

    private static readonly HashSet<string> ImageExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp"];
    private static readonly HashSet<string> VideoExtensions = [".mp4", ".mov", ".webm", ".mkv", ".avi"];

    private static readonly Regex YoutubeIdRegex = new(
        @"(?:youtube\.com/(?:watch\?(?:.*&)?v=|embed/|shorts/|live/)|youtu\.be/)([A-Za-z0-9_-]{11})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly IMongoDbContext _context;
    private readonly Cloudinary _cloudinary;
    private readonly ILogger<KnowledgeService> _logger;

    public KnowledgeService(IMongoDbContext context, Cloudinary cloudinary, ILogger<KnowledgeService> logger)
    {
        _context = context;
        _cloudinary = cloudinary;
        _logger = logger;
    }

    // ───────────────────────────── Bài viết ─────────────────────────────

    public async Task<KnowledgePostPageDto> GetPostsAsync(string? search, int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var filter = Builders<KnowledgePost>.Filter.Empty;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var regex = new BsonRegularExpression(Regex.Escape(search.Trim()), "i");
            filter = Builders<KnowledgePost>.Filter.Or(
                Builders<KnowledgePost>.Filter.Regex(p => p.Title, regex),
                Builders<KnowledgePost>.Filter.Regex(p => p.Summary, regex));
        }

        var total = await _context.KnowledgePosts.CountDocumentsAsync(filter);
        var posts = await _context.KnowledgePosts
            .Find(filter)
            .SortByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        var items = posts.Select(p => new KnowledgePostSummaryDto(
            p.Id, p.Title, p.Summary, p.CoverImageUrl, p.AuthorName,
            p.CommentCount, p.Media.Count, p.CreatedAt, p.UpdatedAt)).ToList();

        return new KnowledgePostPageDto(items, total, page, pageSize);
    }

    public async Task<KnowledgePostDto?> GetPostAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var post = await _context.KnowledgePosts.Find(p => p.Id == id).FirstOrDefaultAsync();
        return post is null ? null : MapToDto(post);
    }

    public async Task<(bool Success, string? Error, KnowledgePostDto? Post)> CreatePostAsync(
        SaveKnowledgePostRequest request, string authorId, string authorName)
    {
        var (ok, error, media) = ValidateRequest(request);
        if (!ok) return (false, error, null);

        var now = DateTime.UtcNow;
        var post = new KnowledgePost
        {
            Title = request.Title.Trim(),
            Summary = request.Summary?.Trim() ?? string.Empty,
            Content = request.Content?.Trim() ?? string.Empty,
            Media = media!,
            CoverImageUrl = ResolveCover(request.CoverImageUrl, media!),
            AuthorId = authorId,
            AuthorName = authorName,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _context.KnowledgePosts.InsertOneAsync(post);
        return (true, null, MapToDto(post));
    }

    public async Task<(bool Success, string? Error, KnowledgePostDto? Post)> UpdatePostAsync(
        string id, SaveKnowledgePostRequest request)
    {
        if (!ObjectId.TryParse(id, out _)) return (false, "Không tìm thấy bài viết.", null);
        var post = await _context.KnowledgePosts.Find(p => p.Id == id).FirstOrDefaultAsync();
        if (post is null) return (false, "Không tìm thấy bài viết.", null);

        var (ok, error, media) = ValidateRequest(request);
        if (!ok) return (false, error, null);

        // ── Media bị gỡ khỏi bài → xóa trên Cloudinary ──
        var keptIds = media!.Where(m => m.PublicId != null).Select(m => m.PublicId).ToHashSet();
        var removed = post.Media.Where(m => m.PublicId != null && !keptIds.Contains(m.PublicId)).ToList();

        post.Title = request.Title.Trim();
        post.Summary = request.Summary?.Trim() ?? string.Empty;
        post.Content = request.Content?.Trim() ?? string.Empty;
        post.Media = media!;
        post.CoverImageUrl = ResolveCover(request.CoverImageUrl, media!);
        post.UpdatedAt = DateTime.UtcNow;

        await _context.KnowledgePosts.ReplaceOneAsync(p => p.Id == id, post);
        await DestroyMediaAsync(removed);
        return (true, null, MapToDto(post));
    }

    public async Task<(bool Success, string? Error)> DeletePostAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _)) return (false, "Không tìm thấy bài viết.");
        var post = await _context.KnowledgePosts.Find(p => p.Id == id).FirstOrDefaultAsync();
        if (post is null) return (false, "Không tìm thấy bài viết.");

        // ── Xóa file trên Cloudinary TRƯỚC: lỗi thì giữ bài để Admin thử lại, tránh mất dấu file ──
        var failed = await DestroyMediaAsync(post.Media);
        if (failed.Count > 0)
        {
            // Bỏ các media đã xóa thành công khỏi bài để lần thử lại chỉ xử lý phần còn lại
            post.Media = post.Media
                .Where(m => string.IsNullOrEmpty(m.PublicId) || failed.Contains(m.PublicId))
                .ToList();
            if (post.CoverImageUrl is not null && post.Media.All(m => m.Url != post.CoverImageUrl))
                post.CoverImageUrl = post.Media.FirstOrDefault(m => m.Type == "image")?.Url;
            await _context.KnowledgePosts.ReplaceOneAsync(p => p.Id == id, post);

            return (false, $"Xóa {failed.Count} file trên Cloudinary thất bại. Bài viết chưa bị xóa, vui lòng thử lại.");
        }

        await _context.KnowledgePosts.DeleteOneAsync(p => p.Id == id);
        await _context.KnowledgeComments.DeleteManyAsync(c => c.PostId == id);
        return (true, null);
    }

    public async Task<(bool Success, string? Error, KnowledgeMediaDto? Media)> UploadMediaAsync(IFormFile file)
    {
        if (file is null || file.Length == 0)
            return (false, "File không hợp lệ hoặc rỗng.", null);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var isImage = ImageExtensions.Contains(ext);
        var isVideo = VideoExtensions.Contains(ext);
        if (!isImage && !isVideo)
            return (false, "Chỉ hỗ trợ ảnh (jpg, png, gif, webp, bmp) hoặc video (mp4, mov, webm, mkv, avi).", null);

        await using var stream = file.OpenReadStream();
        var description = new FileDescription(file.FileName, stream);
        var publicId = Guid.NewGuid().ToString("N");

        UploadResult result = isImage
            ? await _cloudinary.UploadAsync(new ImageUploadParams
            {
                File = description, Folder = CloudinaryFolder, PublicId = publicId, Overwrite = false
            })
            : await _cloudinary.UploadLargeAsync(new VideoUploadParams
            {
                File = description, Folder = CloudinaryFolder, PublicId = publicId, Overwrite = false
            });

        if (result.Error is not null)
            return (false, $"Upload Cloudinary thất bại: {result.Error.Message}", null);

        return (true, null, new KnowledgeMediaDto(
            isImage ? "image" : "video",
            result.SecureUrl.ToString(),
            result.PublicId,
            file.FileName));
    }

    public async Task<(bool Success, string? Error)> DeleteUploadedMediaAsync(string publicId, string type)
    {
        if (string.IsNullOrWhiteSpace(publicId) || !publicId.StartsWith($"{CloudinaryFolder}/"))
            return (false, "Media không hợp lệ.");

        // ── Không cho xóa media đang được bài viết khác sử dụng ──
        var inUse = await _context.KnowledgePosts
            .Find(Builders<KnowledgePost>.Filter.ElemMatch(p => p.Media, m => m.PublicId == publicId))
            .AnyAsync();
        if (inUse) return (true, null);

        await DestroyMediaAsync([new KnowledgeMedia { PublicId = publicId, Type = type }]);
        return (true, null);
    }

    // ───────────────────────────── Bình luận ─────────────────────────────

    public async Task<List<KnowledgeCommentDto>?> GetCommentsAsync(string postId)
    {
        if (!ObjectId.TryParse(postId, out _)) return null;
        var exists = await _context.KnowledgePosts.Find(p => p.Id == postId).AnyAsync();
        if (!exists) return null;

        var comments = await _context.KnowledgeComments
            .Find(c => c.PostId == postId)
            .SortBy(c => c.CreatedAt)
            .ToListAsync();

        return comments.Select(MapToDto).ToList();
    }

    public async Task<(bool Success, string? Error, KnowledgeCommentDto? Comment)> AddCommentAsync(
        string postId, string userId, string role, string content)
    {
        content = content?.Trim() ?? string.Empty;
        if (content.Length == 0) return (false, "Nội dung bình luận không được để trống.", null);
        if (content.Length > MaxCommentLength)
            return (false, $"Bình luận tối đa {MaxCommentLength} ký tự.", null);

        if (!ObjectId.TryParse(postId, out _)) return (false, "Không tìm thấy bài viết.", null);
        var exists = await _context.KnowledgePosts.Find(p => p.Id == postId).AnyAsync();
        if (!exists) return (false, "Không tìm thấy bài viết.", null);

        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        if (user is null) return (false, "Không tìm thấy người dùng.", null);

        var comment = new KnowledgeComment
        {
            PostId = postId,
            UserId = userId,
            UserName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName,
            Role = role,
            Content = content,
            CreatedAt = DateTime.UtcNow
        };

        await _context.KnowledgeComments.InsertOneAsync(comment);
        await _context.KnowledgePosts.UpdateOneAsync(
            p => p.Id == postId,
            Builders<KnowledgePost>.Update.Inc(p => p.CommentCount, 1));

        return (true, null, MapToDto(comment));
    }

    public async Task<(bool Success, string? Error, int StatusCode)> DeleteCommentAsync(
        string postId, string commentId, string userId, bool isAdmin)
    {
        if (!ObjectId.TryParse(commentId, out _)) return (false, "Không tìm thấy bình luận.", 404);
        var comment = await _context.KnowledgeComments
            .Find(c => c.Id == commentId && c.PostId == postId)
            .FirstOrDefaultAsync();
        if (comment is null) return (false, "Không tìm thấy bình luận.", 404);

        if (!isAdmin && comment.UserId != userId)
            return (false, "Bạn chỉ được xóa bình luận của mình.", 403);

        var result = await _context.KnowledgeComments.DeleteOneAsync(c => c.Id == commentId);
        if (result.DeletedCount > 0)
        {
            await _context.KnowledgePosts.UpdateOneAsync(
                p => p.Id == postId,
                Builders<KnowledgePost>.Update.Inc(p => p.CommentCount, -1));
        }

        return (true, null, 200);
    }

    // ───────────────────────────── Helpers ─────────────────────────────

    private static (bool Ok, string? Error, List<KnowledgeMedia>? Media) ValidateRequest(SaveKnowledgePostRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Title))
            return (false, "Tiêu đề không được để trống.", null);
        if (request.Title.Trim().Length > 300)
            return (false, "Tiêu đề tối đa 300 ký tự.", null);

        var media = new List<KnowledgeMedia>();
        foreach (var m in request.Media ?? [])
        {
            if (m.Type == "youtube")
            {
                var match = YoutubeIdRegex.Match(m.Url ?? string.Empty);
                if (!match.Success)
                    return (false, $"Link YouTube không hợp lệ: {m.Url}", null);

                media.Add(new KnowledgeMedia
                {
                    Type = "youtube",
                    Url = $"https://www.youtube.com/embed/{match.Groups[1].Value}"
                });
            }
            else if (m.Type is "image" or "video")
            {
                // Chỉ chấp nhận media đã upload qua endpoint của hệ thống (folder knowledge/)
                if (string.IsNullOrWhiteSpace(m.PublicId) || !m.PublicId.StartsWith($"{CloudinaryFolder}/")
                    || string.IsNullOrWhiteSpace(m.Url) || !m.Url.StartsWith("https://res.cloudinary.com/"))
                    return (false, "Media không hợp lệ.", null);

                media.Add(new KnowledgeMedia
                {
                    Type = m.Type,
                    Url = m.Url,
                    PublicId = m.PublicId,
                    FileName = m.FileName
                });
            }
            else
            {
                return (false, "Loại media không hợp lệ.", null);
            }
        }

        return (true, null, media);
    }

    private static string? ResolveCover(string? requested, List<KnowledgeMedia> media)
    {
        var images = media.Where(m => m.Type == "image").Select(m => m.Url).ToList();
        if (!string.IsNullOrWhiteSpace(requested) && images.Contains(requested)) return requested;
        return images.FirstOrDefault();
    }

    /// <summary>Xóa media trên Cloudinary. Trả về PublicId các file xóa thất bại.</summary>
    private async Task<HashSet<string>> DestroyMediaAsync(IEnumerable<KnowledgeMedia> media)
    {
        var failed = new HashSet<string>();
        foreach (var m in media.Where(m => !string.IsNullOrEmpty(m.PublicId)))
        {
            try
            {
                var result = await _cloudinary.DestroyAsync(new DeletionParams(m.PublicId)
                {
                    ResourceType = m.Type == "video" ? ResourceType.Video : ResourceType.Image,
                    Invalidate = true // xóa luôn bản cache trên CDN
                });
                if (result.Result != "ok" && result.Result != "not found")
                {
                    failed.Add(m.PublicId!);
                    _logger.LogWarning("Không xóa được media {PublicId}: {Error}", m.PublicId, result.Error?.Message);
                }
            }
            catch (Exception ex)
            {
                failed.Add(m.PublicId!);
                _logger.LogWarning(ex, "Lỗi khi xóa media {PublicId} trên Cloudinary", m.PublicId);
            }
        }
        return failed;
    }

    private static KnowledgePostDto MapToDto(KnowledgePost p) => new(
        p.Id, p.Title, p.Summary, p.Content, p.CoverImageUrl,
        p.Media.Select(m => new KnowledgeMediaDto(m.Type, m.Url, m.PublicId, m.FileName)).ToList(),
        p.AuthorName, p.CommentCount, p.CreatedAt, p.UpdatedAt);

    private static KnowledgeCommentDto MapToDto(KnowledgeComment c) => new(
        c.Id, c.PostId, c.UserId, c.UserName, c.Role, c.Content, c.CreatedAt);
}
