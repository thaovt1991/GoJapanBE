using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GoJapanBE.Constants;
using GoJapanBE.Configuration;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface ICourseFileService
{
    Task<List<CourseFileDto>> GetFilesByCourseAsync(string courseId);
    Task<CourseFileDto?> GetFileByIdAsync(string courseId, string fileId);
    Task<(bool Success, string? Error, CourseFileDto? File)> UploadAsync(
        string courseId, IFormFile file, string uploadedBy,
        string? objectId = null, string? objectType = null);
    Task<(bool Success, string? Error, CourseFileDto? File)> ToggleShareAsync(
        string courseId, string fileId, bool enable);
    Task<(bool Success, string? Error)> DeleteAsync(string courseId, string fileId);
    Task<SharedFileResponse?> GetSharedFileAsync(string shareToken);
    Task<(Stream? Stream, string ContentType, string FileName)?> OpenFileStreamAsync(string courseId, string fileId);
    Task<(Stream? Stream, string ContentType, string FileName)?> OpenSharedFileStreamAsync(string shareToken);
    Task<(bool Success, string? Error, List<StudentCourseFileDto> Files)> GetSharedFilesForStudentAsync(
        string courseId, string userId);
    Task<(Stream? Stream, string ContentType, string FileName)?> OpenStudentSharedFileStreamAsync(
        string courseId, string fileId, string userId);

    /// <summary>Danh sách file đính kèm của bài học (không kiểm tra quyền — controller kiểm tra trước).</summary>
    Task<List<LessonFileDto>> GetLessonFilesAsync(string courseId, string lessonId);
    Task<(Stream? Stream, string ContentType, string FileName)?> OpenLessonFileStreamAsync(
        string courseId, string lessonId, string fileId);

    /// <summary>Xóa file đính kèm (Cloudinary + DB) của các bài học bị gỡ khỏi khóa.</summary>
    Task DeleteLessonFilesAsync(string courseId, IEnumerable<string> lessonIds);
    /// <summary>Xóa toàn bộ file của khóa học trên Cloudinary (theo folder) và trong DB.</summary>
    Task DeleteAllCourseFilesAsync(string courseId);
}

public class CourseFileService : ICourseFileService
{
    private readonly IMongoDbContext _context;
    private readonly Cloudinary _cloudinary;
    private readonly CloudinarySettings _cloudinarySettings;
    private readonly AppSettings _appSettings;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<CourseFileService> _logger;

    private static readonly HashSet<string> ImageExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".svg"];
    private static readonly HashSet<string> VideoExtensions = [".mp4", ".mov", ".avi", ".webm", ".mkv"];
    /// <summary>Cloudinary lưu audio dưới resource type "video".</summary>
    private static readonly HashSet<string> AudioExtensions = [".mp3", ".wav", ".m4a", ".aac", ".ogg", ".flac"];

    public CourseFileService(
        IMongoDbContext context,
        Cloudinary cloudinary,
        CloudinarySettings cloudinarySettings,
        AppSettings appSettings,
        IHttpClientFactory httpClientFactory,
        ILogger<CourseFileService> logger)
    {
        _context = context;
        _cloudinary = cloudinary;
        _cloudinarySettings = cloudinarySettings;
        _appSettings = appSettings;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<List<CourseFileDto>> GetFilesByCourseAsync(string courseId)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            return [];

        // ── Lấy danh sách file metadata từ MongoDB theo folder khóa học ──
        var files = await _context.CourseFiles
            .Find(f => f.CourseId == courseId.Trim())
            .SortByDescending(f => f.UploadedAt)
            .ToListAsync();

        return files.Select(MapToDto).ToList();
    }

    public async Task<CourseFileDto?> GetFileByIdAsync(string courseId, string fileId)
    {
        var file = await FindFileAsync(courseId, fileId);
        return file is null ? null : MapToDto(file);
    }

    public async Task<(bool Success, string? Error, CourseFileDto? File)> UploadAsync(
        string courseId,
        IFormFile file,
        string uploadedBy,
        string? objectId = null,
        string? objectType = null)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            return (false, "Mã khóa học không hợp lệ.", null);

        if (file is null || file.Length == 0)
            return (false, "File không hợp lệ hoặc rỗng.", null);

        var trimmedCourseId = courseId.Trim();

        // ── Kiểm tra khóa học tồn tại ──
        var course = await _context.Courses
            .Find(c => c.CourseId == trimmedCourseId)
            .FirstOrDefaultAsync();

        if (course is null)
            return (false, "Khóa học không tồn tại.", null);

        var (resolveSuccess, resolveError, resolvedObjectId, resolvedObjectType) =
            ResolveObjectTarget(trimmedCourseId, course, objectId, objectType);

        if (!resolveSuccess)
            return (false, resolveError, null);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var resourceType = GetResourceType(ext);
        var folder = GetCloudinaryFolder(trimmedCourseId);
        // PublicId chỉ cần guid + extension — folder đã chứa courseId
        var publicId = $"{Guid.NewGuid():N}{ext}";

        await using var stream = file.OpenReadStream();

        // ── Upload lên Cloudinary vào folder courses/{courseId} ──
        var uploadResult = await UploadToCloudinaryAsync(stream, file.FileName, folder, publicId, resourceType);

        if (uploadResult.Error is not null)
            return (false, $"Upload Cloudinary thất bại: {uploadResult.Error.Message}", null);

        var courseFile = new CourseFile
        {
            CourseId = trimmedCourseId,
            ObjectId = resolvedObjectId!,
            ObjectType = resolvedObjectType!,
            FileName = file.FileName,
            CloudinaryPublicId = uploadResult.PublicId,
            ResourceType = resourceType,
            FileUrl = EnsureFileExtension(uploadResult.SecureUrl.ToString(), file.FileName),
            ContentType = file.ContentType,
            FileSizeBytes = file.Length,
            IsShared = false,
            UploadedAt = DateTime.UtcNow,
            UploadedBy = uploadedBy
        };

        await _context.CourseFiles.InsertOneAsync(courseFile);
        return (true, null, MapToDto(courseFile));
    }

    public async Task<(bool Success, string? Error, CourseFileDto? File)> ToggleShareAsync(
        string courseId,
        string fileId,
        bool enable)
    {
        var file = await FindFileAsync(courseId, fileId);
        if (file is null)
            return (false, "Không tìm thấy file.", null);

        var filter = Builders<CourseFile>.Filter.Eq(f => f.Id, file.Id);
        UpdateDefinition<CourseFile> update;

        if (enable)
        {
            // ── Bật chia sẻ: sinh ShareToken nếu chưa có ──
            var token = string.IsNullOrEmpty(file.ShareToken)
                ? Guid.NewGuid().ToString("N")
                : file.ShareToken;

            update = Builders<CourseFile>.Update
                .Set(f => f.IsShared, true)
                .Set(f => f.ShareToken, token);

            file.IsShared = true;
            file.ShareToken = token;
        }
        else
        {
            update = Builders<CourseFile>.Update.Set(f => f.IsShared, false);
            file.IsShared = false;
        }

        await _context.CourseFiles.UpdateOneAsync(filter, update);
        return (true, null, MapToDto(file));
    }

    public async Task<(bool Success, string? Error)> DeleteAsync(string courseId, string fileId)
    {
        var file = await FindFileAsync(courseId, fileId);
        if (file is null)
            return (false, "Không tìm thấy file.");

        // ── Xóa file trên Cloudinary theo PublicId và ResourceType ──
        var deleteParams = new DeletionParams(file.CloudinaryPublicId)
        {
            ResourceType = ParseResourceType(file.ResourceType)
        };

        var deleteResult = await _cloudinary.DestroyAsync(deleteParams);
        if (deleteResult.Result != "ok" && deleteResult.Result != "not found")
            return (false, $"Xóa file trên Cloudinary thất bại: {deleteResult.Error?.Message}");

        // ── Xóa metadata trong MongoDB ──
        await _context.CourseFiles.DeleteOneAsync(f => f.Id == file.Id);
        return (true, null);
    }

    public async Task<SharedFileResponse?> GetSharedFileAsync(string shareToken)
    {
        if (string.IsNullOrWhiteSpace(shareToken))
            return null;

        var file = await _context.CourseFiles
            .Find(f => f.ShareToken == shareToken && f.IsShared)
            .FirstOrDefaultAsync();

        if (file is null)
            return null;

        return new SharedFileResponse(
            file.FileName,
            file.FileUrl,
            BuildSharedViewUrl(file.ShareToken!),
            file.ResourceType,
            file.ContentType,
            file.FileSizeBytes,
            file.CourseId);
    }

    public async Task<(Stream? Stream, string ContentType, string FileName)?> OpenFileStreamAsync(
        string courseId,
        string fileId)
    {
        var file = await FindFileAsync(courseId, fileId);
        if (file is null) return null;
        return await FetchCloudinaryStreamAsync(file);
    }

    public async Task<(Stream? Stream, string ContentType, string FileName)?> OpenSharedFileStreamAsync(
        string shareToken)
    {
        if (string.IsNullOrWhiteSpace(shareToken))
            return null;

        var file = await _context.CourseFiles
            .Find(f => f.ShareToken == shareToken && f.IsShared)
            .FirstOrDefaultAsync();

        if (file is null) return null;
        return await FetchCloudinaryStreamAsync(file);
    }

    public async Task<(bool Success, string? Error, List<StudentCourseFileDto> Files)> GetSharedFilesForStudentAsync(
        string courseId,
        string userId)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            return (false, "Mã khóa học không hợp lệ.", []);

        // ── Chỉ học viên đã đăng ký khóa học mới được xem danh sách file share ──
        if (!await IsStudentEnrolledAsync(userId, courseId))
            return (false, "Bạn chưa đăng ký khóa học này.", []);

        var files = await _context.CourseFiles
            .Find(f => f.CourseId == courseId.Trim() && f.IsShared)
            .SortByDescending(f => f.UploadedAt)
            .ToListAsync();

        return (true, null, files.Select(MapToStudentDto).ToList());
    }

    public async Task<(Stream? Stream, string ContentType, string FileName)?> OpenStudentSharedFileStreamAsync(
        string courseId,
        string fileId,
        string userId)
    {
        if (!await IsStudentEnrolledAsync(userId, courseId))
        {
            _logger.LogWarning("View denied: user {UserId} not enrolled in {CourseId}", userId, courseId);
            return null;
        }

        // ── Chỉ file đã bật IsShared mới được học viên truy cập ──
        var file = await _context.CourseFiles
            .Find(f => f.Id == fileId && f.CourseId == courseId.Trim() && f.IsShared)
            .FirstOrDefaultAsync();

        if (file is null) return null;
        return await FetchCloudinaryStreamAsync(file);
    }

    public async Task<List<LessonFileDto>> GetLessonFilesAsync(string courseId, string lessonId)
    {
        if (string.IsNullOrWhiteSpace(courseId) || string.IsNullOrWhiteSpace(lessonId))
            return [];

        var files = await _context.CourseFiles
            .Find(f => f.CourseId == courseId.Trim()
                && f.ObjectType == FileObjectTypes.Lesson
                && f.ObjectId == lessonId.Trim())
            .SortBy(f => f.UploadedAt)
            .ToListAsync();

        return files.Select(MapToLessonDto).ToList();
    }

    public async Task<(Stream? Stream, string ContentType, string FileName)?> OpenLessonFileStreamAsync(
        string courseId, string lessonId, string fileId)
    {
        if (string.IsNullOrWhiteSpace(courseId) || string.IsNullOrWhiteSpace(lessonId) || string.IsNullOrWhiteSpace(fileId))
            return null;

        var file = await _context.CourseFiles
            .Find(f => f.Id == fileId
                && f.CourseId == courseId.Trim()
                && f.ObjectType == FileObjectTypes.Lesson
                && f.ObjectId == lessonId.Trim())
            .FirstOrDefaultAsync();

        return file is null ? null : await FetchCloudinaryStreamAsync(file);
    }

    public async Task DeleteLessonFilesAsync(string courseId, IEnumerable<string> lessonIds)
    {
        var ids = lessonIds.Where(id => !string.IsNullOrWhiteSpace(id)).ToList();
        if (string.IsNullOrWhiteSpace(courseId) || ids.Count == 0)
            return;

        var files = await _context.CourseFiles
            .Find(f => f.CourseId == courseId.Trim()
                && f.ObjectType == FileObjectTypes.Lesson
                && ids.Contains(f.ObjectId))
            .ToListAsync();

        foreach (var file in files)
        {
            try
            {
                var result = await _cloudinary.DestroyAsync(new DeletionParams(file.CloudinaryPublicId)
                {
                    ResourceType = ParseResourceType(file.ResourceType),
                    Invalidate = true
                });
                if (result.Result != "ok" && result.Result != "not found")
                    _logger.LogWarning("Không xóa được file bài học {PublicId}: {Error}",
                        file.CloudinaryPublicId, result.Error?.Message);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi khi xóa file bài học {PublicId} trên Cloudinary", file.CloudinaryPublicId);
            }
        }

        await _context.CourseFiles.DeleteManyAsync(f => files.Select(x => x.Id).Contains(f.Id));
    }

    public async Task DeleteAllCourseFilesAsync(string courseId)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            return;

        var trimmed = courseId.Trim();
        var prefix = $"{GetCloudinaryFolder(trimmed)}/";

        // ── Xóa theo prefix folder: dọn cả file không còn bản ghi trong DB ──
        foreach (var type in new[] { ResourceType.Image, ResourceType.Video, ResourceType.Raw })
        {
            try
            {
                var result = await _cloudinary.DeleteResourcesAsync(new DelResParams
                {
                    Prefix = prefix,
                    ResourceType = type,
                    Type = "upload",
                    Invalidate = true
                });
                if (result.Error is not null)
                    _logger.LogWarning("Xóa {Type} của khóa {CourseId} trên Cloudinary thất bại: {Error}",
                        type, trimmed, result.Error.Message);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi khi xóa {Type} của khóa {CourseId} trên Cloudinary", type, trimmed);
            }
        }

        try
        {
            await _cloudinary.DeleteFolderAsync(GetCloudinaryFolder(trimmed));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Không xóa được folder rỗng của khóa {CourseId}", trimmed);
        }

        await _context.CourseFiles.DeleteManyAsync(f => f.CourseId == trimmed);
    }

    private static LessonFileDto MapToLessonDto(CourseFile file) =>
        new(
            file.Id,
            file.ObjectId,
            file.FileName,
            file.ResourceType,
            file.ContentType,
            file.FileSizeBytes,
            file.UploadedAt,
            file.ResourceType is "image" or "video" ? file.FileUrl : null,
            IsOfficeFile(file.FileName) ? EnsureFileExtension(file.FileUrl, file.FileName) : null);

    /// <summary>Kiểm tra học viên đã đăng ký khóa học (CourseId nằm trong EnrolledCourseIds).</summary>
    private async Task<bool> IsStudentEnrolledAsync(string userId, string courseId)
    {
        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        if (user is null || user.Role != Roles.Student)
            return false;

        return user.EnrolledCourseIds.Contains(courseId.Trim());
    }

    private static StudentCourseFileDto MapToStudentDto(CourseFile file) =>
        new(
            file.Id,
            file.CourseId,
            ResolveStoredObjectId(file),
            ResolveStoredObjectType(file),
            file.FileName,
            file.ResourceType,
            file.ContentType,
            file.FileSizeBytes,
            file.UploadedAt,
            IsOfficeFile(file.FileName) ? EnsureFileExtension(file.FileUrl, file.FileName) : null);

    private static readonly HashSet<string> OfficeExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx" };

    private static bool IsOfficeFile(string fileName) =>
        OfficeExtensions.Contains(Path.GetExtension(fileName));

    /// <summary>Tải file từ Cloudinary và trả stream với Content-Disposition inline.</summary>
    private async Task<(Stream? Stream, string ContentType, string FileName)?> FetchCloudinaryStreamAsync(
        CourseFile file)
    {
        var url = EnsureFileExtension(file.FileUrl, file.FileName);
        var client = _httpClientFactory.CreateClient();

        try
        {
            var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode)
            {
                response.Headers.TryGetValues("x-cld-error", out var cldError);
                _logger.LogWarning(
                    "Cloudinary fetch failed: {Status} {CldError} | fileId={FileId} url={Url}",
                    (int)response.StatusCode, cldError?.FirstOrDefault(), file.Id, url);
                return null;
            }

            var stream = await response.Content.ReadAsStreamAsync();
            var contentType = !string.IsNullOrWhiteSpace(file.ContentType)
                ? file.ContentType
                : response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";

            return (stream, contentType, file.FileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cloudinary fetch exception | fileId={FileId} url={Url}", file.Id, url);
            return null;
        }
    }

    /// <summary>Đảm bảo URL Cloudinary raw có đuôi file (.pdf, .docx...) để trình duyệt xem inline.</summary>
    private static string EnsureFileExtension(string url, string fileName)
    {
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(ext))
            return url;

        var uri = url.Split('?')[0];
        if (uri.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            return url;

        return url + ext;
    }

    private string BuildAdminViewUrl(string courseId, string fileId) =>
        $"/api/admin/courses/{courseId}/files/{fileId}/view";

    private string BuildSharedViewUrl(string shareToken) =>
        $"/api/files/share/{shareToken}/view";

    private async Task<CourseFile?> FindFileAsync(string courseId, string fileId)
    {
        if (string.IsNullOrWhiteSpace(courseId) || string.IsNullOrWhiteSpace(fileId))
            return null;

        return await _context.CourseFiles
            .Find(f => f.Id == fileId && f.CourseId == courseId.Trim())
            .FirstOrDefaultAsync();
    }

    /// <summary>Đường dẫn folder trên Cloudinary: gojapan/courses/{courseId}</summary>
    private string GetCloudinaryFolder(string courseId) =>
        $"{_cloudinarySettings.RootFolder}/courses/{courseId}";

    private CourseFileDto MapToDto(CourseFile file) =>
        new(
            file.Id,
            file.CourseId,
            ResolveStoredObjectId(file),
            ResolveStoredObjectType(file),
            file.FileName,
            file.FileUrl,
            BuildAdminViewUrl(file.CourseId, file.Id),
            file.ResourceType,
            file.ContentType,
            file.FileSizeBytes,
            file.IsShared,
            file.ShareToken,
            file.IsShared && !string.IsNullOrEmpty(file.ShareToken)
                ? $"{_appSettings.FrontendUrl.TrimEnd('/')}/share/file/{file.ShareToken}"
                : null,
            file.UploadedAt,
            file.UploadedBy);

    /// <summary>Chuẩn hóa ObjectId/ObjectType — tương thích bản ghi cũ chỉ có CourseId.</summary>
    private static string ResolveStoredObjectId(CourseFile file) =>
        string.IsNullOrWhiteSpace(file.ObjectId) ? file.CourseId : file.ObjectId;

    private static string ResolveStoredObjectType(CourseFile file) =>
        string.IsNullOrWhiteSpace(file.ObjectType) ? FileObjectTypes.Course : file.ObjectType;

    private static (bool Success, string? Error, string? ObjectId, string? ObjectType) ResolveObjectTarget(
        string courseId,
        Course course,
        string? objectId,
        string? objectType)
    {
        var resolvedObjectType = string.IsNullOrWhiteSpace(objectType)
            ? FileObjectTypes.Course
            : objectType.Trim();

        if (!FileObjectTypes.IsValid(resolvedObjectType))
            return (false, "ObjectType không hợp lệ. Giá trị cho phép: Course, Lesson.", null, null);

        var resolvedObjectId = string.IsNullOrWhiteSpace(objectId)
            ? courseId
            : objectId.Trim();

        if (resolvedObjectType == FileObjectTypes.Course)
        {
            if (!string.Equals(resolvedObjectId, courseId, StringComparison.Ordinal))
                return (false, "ObjectId phải trùng mã khóa học khi ObjectType là Course.", null, null);
        }
        else if (resolvedObjectType == FileObjectTypes.Lesson)
        {
            if (!course.Lessons.Any(l => l.LessonId == resolvedObjectId))
                return (false, "Bài học không tồn tại trong khóa học.", null, null);
        }

        return (true, null, resolvedObjectId, resolvedObjectType);
    }

    private async Task<UploadResult> UploadToCloudinaryAsync(
        Stream stream,
        string fileName,
        string folder,
        string publicId,
        string resourceType)
    {
        var fileDescription = new FileDescription(fileName, stream);

        return resourceType switch
        {
            "image" => await _cloudinary.UploadAsync(new ImageUploadParams
            {
                File = fileDescription,
                Folder = folder,
                PublicId = publicId,
                UseFilename = true,
                UniqueFilename = false,
                Overwrite = false
            }),
            "video" => await _cloudinary.UploadLargeAsync(new VideoUploadParams
            {
                File = fileDescription,
                Folder = folder,
                PublicId = publicId,
                UseFilename = true,
                UniqueFilename = false,
                Overwrite = false
            }),
            _ => await _cloudinary.UploadAsync(new RawUploadParams
            {
                File = fileDescription,
                Folder = folder,
                PublicId = publicId,
                UseFilename = true,
                UniqueFilename = false,
                Overwrite = false
            })
        };
    }

    private static string GetResourceType(string extension) =>
        ImageExtensions.Contains(extension) ? "image"
        : VideoExtensions.Contains(extension) || AudioExtensions.Contains(extension) ? "video"
        : "raw";

    private static ResourceType ParseResourceType(string resourceType) =>
        resourceType switch
        {
            "image" => ResourceType.Image,
            "video" => ResourceType.Video,
            _ => ResourceType.Raw
        };
}
