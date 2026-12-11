using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IUserAvatarService
{
    /// <summary>Upload ảnh đại diện mới cho user, xóa ảnh cũ trên Cloudinary. Trả URL ảnh mới.</summary>
    Task<(bool Success, string? Error, string? AvatarUrl)> UploadAsync(string userId, IFormFile file);

    /// <summary>Gỡ ảnh đại diện (xóa trên Cloudinary và trong DB).</summary>
    Task<(bool Success, string? Error)> RemoveAsync(string userId);

    /// <summary>Xóa ảnh trên Cloudinary theo publicId — lỗi chỉ ghi log, không ném ra ngoài.</summary>
    Task DeleteFromCloudinaryAsync(string? publicId);
}

/// <summary>
/// Quản lý ảnh đại diện người dùng. Ảnh lưu ở folder Cloudinary "avatars/",
/// Frontend đã cắt vuông và thu nhỏ trước khi gửi; Backend vẫn kiểm tra loại file / dung lượng
/// và yêu cầu Cloudinary giới hạn kích thước 512×512.
/// </summary>
public class UserAvatarService : IUserAvatarService
{
    public const string CloudinaryFolder = "avatars";

    /// <summary>Giới hạn dung lượng ảnh đại diện: 5 MB.</summary>
    public const long MaxFileSize = 5 * 1024 * 1024;

    private static readonly HashSet<string> ImageExtensions = [".jpg", ".jpeg", ".png", ".webp", ".gif"];

    private static readonly Dictionary<string, string> ContentTypeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/gif"] = ".gif"
    };

    private readonly IMongoDbContext _context;
    private readonly Cloudinary _cloudinary;
    private readonly ILogger<UserAvatarService> _logger;

    public UserAvatarService(IMongoDbContext context, Cloudinary cloudinary, ILogger<UserAvatarService> logger)
    {
        _context = context;
        _cloudinary = cloudinary;
        _logger = logger;
    }

    public async Task<(bool Success, string? Error, string? AvatarUrl)> UploadAsync(string userId, IFormFile file)
    {
        if (file is null || file.Length == 0)
            return (false, "File không hợp lệ hoặc rỗng.", null);
        if (file.Length > MaxFileSize)
            return (false, "Ảnh vượt quá 5 MB.", null);

        var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
        if (!ImageExtensions.Contains(ext))
        {
            if (!ContentTypeExtensions.TryGetValue(file.ContentType ?? string.Empty, out var mapped))
                return (false, "Chỉ hỗ trợ ảnh JPG, PNG, WEBP, GIF.", null);
            ext = mapped;
        }

        var user = await _context.Users.Find(u => u.Id == userId && u.DeletedAt == null).FirstOrDefaultAsync();
        if (user is null)
            return (false, "Không tìm thấy người dùng.", null);

        await using var stream = file.OpenReadStream();
        var result = await _cloudinary.UploadAsync(new ImageUploadParams
        {
            File = new FileDescription($"avatar{ext}", stream),
            Folder = CloudinaryFolder,
            PublicId = $"{userId}_{Guid.NewGuid():N}",
            Overwrite = false,
            Transformation = new Transformation().Width(512).Height(512).Crop("fill").Gravity("center")
        });

        if (result.Error is not null)
            return (false, $"Upload Cloudinary thất bại: {result.Error.Message}", null);

        var avatarUrl = result.SecureUrl.ToString();
        await _context.Users.UpdateOneAsync(
            u => u.Id == userId,
            Builders<User>.Update
                .Set(u => u.AvatarUrl, avatarUrl)
                .Set(u => u.AvatarPublicId, result.PublicId));

        // Xóa ảnh cũ sau khi đã lưu ảnh mới thành công
        await DeleteFromCloudinaryAsync(user.AvatarPublicId);

        return (true, null, avatarUrl);
    }

    public async Task<(bool Success, string? Error)> RemoveAsync(string userId)
    {
        var user = await _context.Users.Find(u => u.Id == userId && u.DeletedAt == null).FirstOrDefaultAsync();
        if (user is null)
            return (false, "Không tìm thấy người dùng.");

        await _context.Users.UpdateOneAsync(
            u => u.Id == userId,
            Builders<User>.Update
                .Unset(u => u.AvatarUrl)
                .Unset(u => u.AvatarPublicId));

        await DeleteFromCloudinaryAsync(user.AvatarPublicId);
        return (true, null);
    }

    public async Task DeleteFromCloudinaryAsync(string? publicId)
    {
        if (string.IsNullOrWhiteSpace(publicId)) return;
        try
        {
            var result = await _cloudinary.DestroyAsync(new DeletionParams(publicId) { ResourceType = ResourceType.Image });
            if (result.Error is not null)
                _logger.LogWarning("Xóa avatar {PublicId} trên Cloudinary thất bại: {Error}", publicId, result.Error.Message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Xóa avatar {PublicId} trên Cloudinary thất bại.", publicId);
        }
    }
}
