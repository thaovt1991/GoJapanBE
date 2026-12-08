using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

/// <summary>
/// Job nền chạy mỗi ngày: xóa file trong folder Cloudinary "knowledge/" không còn bài viết nào dùng
/// (upload rồi đóng tab không lưu, hoặc xóa trên Cloudinary bị lỗi khi sửa bài).
/// Chỉ xóa file cũ hơn <see cref="MinAge"/> để không đụng file Admin đang soạn dở.
/// </summary>
public class KnowledgeMediaCleanupService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MinAge = TimeSpan.FromHours(24);

    private readonly IMongoDbContext _context;
    private readonly Cloudinary _cloudinary;
    private readonly ILogger<KnowledgeMediaCleanupService> _logger;

    public KnowledgeMediaCleanupService(
        IMongoDbContext context,
        Cloudinary cloudinary,
        ILogger<KnowledgeMediaCleanupService> logger)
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
                    _logger.LogError(ex, "Dọn media Kiến thức Nhật Bản thất bại.");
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
        // ── PublicId đang được bài viết sử dụng ──
        var posts = await _context.KnowledgePosts
            .Find(FilterDefinition<KnowledgePost>.Empty)
            .Project(p => p.Media)
            .ToListAsync(ct);

        var inUse = posts
            .SelectMany(m => m)
            .Where(m => !string.IsNullOrEmpty(m.PublicId))
            .Select(m => m.PublicId!)
            .ToHashSet();

        var total = 0;
        total += await CleanupResourceTypeAsync(ResourceType.Image, inUse, ct);
        total += await CleanupResourceTypeAsync(ResourceType.Video, inUse, ct);

        _logger.LogInformation("Dọn media Kiến thức Nhật Bản: đã xóa {Count} file mồ côi.", total);
    }

    private async Task<int> CleanupResourceTypeAsync(ResourceType resourceType, HashSet<string> inUse, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow - MinAge;
        var orphans = new List<string>();
        string? cursor = null;

        do
        {
            ct.ThrowIfCancellationRequested();
            var result = await _cloudinary.ListResourcesAsync(new ListResourcesByPrefixParams
            {
                Prefix = $"{KnowledgeService.CloudinaryFolder}/",
                Type = "upload",
                ResourceType = resourceType,
                MaxResults = 500,
                NextCursor = cursor
            }, ct);

            if (result.Error is not null)
            {
                _logger.LogWarning("Không liệt kê được {Type} trên Cloudinary: {Error}", resourceType, result.Error.Message);
                return 0;
            }

            foreach (var r in result.Resources ?? [])
            {
                if (inUse.Contains(r.PublicId)) continue;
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
                ResourceType = resourceType,
                Type = "upload",
                Invalidate = true
            }, ct);

            if (res.Error is not null)
            {
                _logger.LogWarning("Xóa lô {Type} mồ côi thất bại: {Error}", resourceType, res.Error.Message);
                continue;
            }
            deleted += res.Deleted?.Count(d => d.Value == "deleted") ?? 0;
        }

        return deleted;
    }
}
