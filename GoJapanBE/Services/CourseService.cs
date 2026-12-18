using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using System.Text.RegularExpressions;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface ICourseService
{
    Task<(bool Success, string? Error, CourseDetailResponse? Response)> CreateCourseAsync(CreateCourseRequest request);
    Task<List<CourseResponse>> GetAllCoursesAsync(string? userId, string? role);
    Task<CourseDetailResponse?> GetCourseDetailAsync(string courseId);
    Task<(bool Success, string? Error, CourseDetailResponse? Response)> UpdateCourseAsync(
        string courseId, UpdateCourseRequest request);
    Task<(bool Success, string? Error, CourseDetailResponse? Response)> SetCourseVisibilityAsync(
        string courseId, bool isHidden);
    Task<(bool Success, string? Error)> DeleteCourseAsync(string courseId);
    Task<List<LessonDto>?> GetLessonsWithContentAsync(string courseId, string userId, string role);
    Task<bool> CanAccessCourseAsync(string courseId, string userId, string role);
}

public class CourseService : ICourseService
{
    private readonly IMongoDbContext _context;
    private readonly ICourseFileService _courseFileService;

    public CourseService(IMongoDbContext context, ICourseFileService courseFileService)
    {
        _context = context;
        _courseFileService = courseFileService;
    }

    public async Task<(bool Success, string? Error, CourseDetailResponse? Response)> CreateCourseAsync(
        CreateCourseRequest request)
    {
        // ── Validate CourseId do Admin nhập — bắt buộc và không được trùng ──
        var courseId = request.CourseId?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(courseId))
            return (false, "Mã khóa học (CourseId) không được để trống.", null);

        var duplicate = await _context.Courses
            .Find(c => c.CourseId == courseId)
            .AnyAsync();

        if (duplicate)
            return (false, $"Mã khóa học '{courseId}' đã tồn tại. Vui lòng chọn mã khác.", null);

        var (imageOk, imageError, image) = NormalizeImage(request.ImageBase64);
        if (!imageOk)
            return (false, imageError, null);

        var priceError = ValidatePrices(request.Price, request.SalePrice);
        if (priceError is not null)
            return (false, priceError, null);

        var (lessons, lessonError) = LessonTree.Build(request.Lessons
            .Select(l => new LessonTree.Item(null, l.ClientKey, l.ParentLessonId, new Lesson
            {
                Title = l.Title,
                Content = l.Content,
                Order = l.Order,
                Vocabularies = LessonMapping.ToVocabularies(l.Vocabularies),
                TitleStyle = LessonMapping.ToTitleStyle(l.TitleStyle)
            }))
            .ToList());
        if (lessons is null)
            return (false, lessonError, null);

        var course = new Course
        {
            CourseId = courseId,
            Title = request.Title,
            Description = request.Description,
            Lecturer = request.Lecturer,
            Duration = request.Duration,
            Price = request.Price,
            SalePrice = request.SalePrice,
            ImageBase64 = image,
            Lessons = lessons
        };

        await _context.Courses.InsertOneAsync(course);
        return (true, null, MapToDetailResponse(course));
    }

    public async Task<List<CourseResponse>> GetAllCoursesAsync(string? userId, string? role)
    {
        FilterDefinition<Course> filter;

        // ── Admin thấy tất cả (kể cả khóa đã ẩn) ──
        if (role == Roles.Admin)
        {
            filter = Builders<Course>.Filter.Empty;
        }
        else
        {
            // ── Công khai: chỉ khóa chưa ẩn; học viên vẫn thấy khóa đã ẩn nếu đã đăng ký trước ──
            var visibleFilter = Builders<Course>.Filter.Eq(c => c.IsHidden, false);

            if (role == Roles.Student && !string.IsNullOrEmpty(userId))
            {
                var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
                var enrolledIds = user?.EnrolledCourseIds ?? [];

                if (enrolledIds.Count > 0)
                {
                    filter = Builders<Course>.Filter.Or(
                        visibleFilter,
                        Builders<Course>.Filter.In(c => c.CourseId, enrolledIds));
                }
                else
                {
                    filter = visibleFilter;
                }
            }
            else
            {
                filter = visibleFilter;
            }
        }

        var courses = await _context.Courses
            .Find(filter)
            .Project<Course>(SummaryProjection)
            .ToListAsync();
        var result = courses.Select(MapToSummaryResponse).ToList();

        // ── Admin: kèm số học viên đã đăng ký từng khóa (đếm từ mảng EnrolledCourseIds) ──
        if (role == Roles.Admin)
        {
            var enrolledLists = await _context.Users
                .Find(Builders<User>.Filter.SizeGt(u => u.EnrolledCourseIds, 0))
                .Project(u => u.EnrolledCourseIds)
                .ToListAsync();

            var counts = enrolledLists
                .SelectMany(ids => ids.Distinct())
                .GroupBy(id => id)
                .ToDictionary(g => g.Key, g => g.Count());

            result = result
                .Select(c => c with { EnrolledCount = counts.GetValueOrDefault(c.CourseId) })
                .ToList();
        }

        return result;
    }

    public async Task<CourseDetailResponse?> GetCourseDetailAsync(string courseId)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            return null;

        var course = await _context.Courses
            .Find(c => c.CourseId == courseId.Trim())
            .FirstOrDefaultAsync();

        return course is null ? null : MapToDetailResponse(course);
    }

    public async Task<(bool Success, string? Error, CourseDetailResponse? Response)> UpdateCourseAsync(
        string courseId,
        UpdateCourseRequest request)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            return (false, "Mã khóa học không hợp lệ.", null);

        if (string.IsNullOrWhiteSpace(request.Title))
            return (false, "Tiêu đề khóa học không được để trống.", null);

        if (string.IsNullOrWhiteSpace(request.Description))
            return (false, "Mô tả khóa học không được để trống.", null);

        if (request.Lessons is null || request.Lessons.Count == 0)
            return (false, "Khóa học phải có ít nhất một bài học.", null);

        var (imageOk, imageError, image) = NormalizeImage(request.ImageBase64);
        if (!imageOk)
            return (false, imageError, null);

        var priceError = ValidatePrices(request.Price, request.SalePrice);
        if (priceError is not null)
            return (false, priceError, null);

        var course = await _context.Courses
            .Find(c => c.CourseId == courseId.Trim())
            .FirstOrDefaultAsync();

        if (course is null)
            return (false, "Không tìm thấy khóa học.", null);

        // ── Cập nhật thông tin cơ bản (CourseId không đổi — tránh lệch EnrolledCourseIds) ──
        // Giữ LessonId cũ nếu có, tạo mới cho bài học thêm mới; ParentLessonId có thể trỏ tới ClientKey của bài mới
        var (updatedLessons, lessonError) = LessonTree.Build(request.Lessons
            .Select(l => new LessonTree.Item(l.LessonId, l.ClientKey, l.ParentLessonId, new Lesson
            {
                Title = l.Title.Trim(),
                Content = l.Content.Trim(),
                Order = l.Order,
                Vocabularies = LessonMapping.ToVocabularies(l.Vocabularies),
                TitleStyle = LessonMapping.ToTitleStyle(l.TitleStyle)
            }))
            .ToList());
        if (updatedLessons is null)
            return (false, lessonError, null);

        var filter = Builders<Course>.Filter.Eq(c => c.CourseId, courseId.Trim());
        var update = Builders<Course>.Update
            .Set(c => c.Title, request.Title.Trim())
            .Set(c => c.Description, request.Description.Trim())
            .Set(c => c.Lecturer, request.Lecturer.Trim())
            .Set(c => c.Duration, request.Duration.Trim())
            .Set(c => c.Price, request.Price)
            .Set(c => c.SalePrice, request.SalePrice)
            .Set(c => c.IsHidden, request.IsHidden)
            .Set(c => c.ImageBase64, image)
            .Set(c => c.Lessons, updatedLessons);

        await _context.Courses.UpdateOneAsync(filter, update);

        // ── Bài học bị gỡ khỏi khóa → xóa file đính kèm (Cloudinary + DB) ──
        var keptLessonIds = updatedLessons.Select(l => l.LessonId).ToHashSet();
        var removedLessonIds = course.Lessons
            .Select(l => l.LessonId)
            .Where(id => !keptLessonIds.Contains(id))
            .ToList();
        if (removedLessonIds.Count > 0)
            await _courseFileService.DeleteLessonFilesAsync(courseId.Trim(), removedLessonIds);

        course.Title = request.Title.Trim();
        course.Description = request.Description.Trim();
        course.Lecturer = request.Lecturer.Trim();
        course.Duration = request.Duration.Trim();
        course.Price = request.Price;
        course.SalePrice = request.SalePrice;
        course.IsHidden = request.IsHidden;
        course.ImageBase64 = image;
        course.Lessons = updatedLessons;

        return (true, null, MapToDetailResponse(course));
    }

    public async Task<(bool Success, string? Error, CourseDetailResponse? Response)> SetCourseVisibilityAsync(
        string courseId,
        bool isHidden)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            return (false, "Mã khóa học không hợp lệ.", null);

        var course = await _context.Courses
            .Find(c => c.CourseId == courseId.Trim())
            .FirstOrDefaultAsync();

        if (course is null)
            return (false, "Không tìm thấy khóa học.", null);

        var filter = Builders<Course>.Filter.Eq(c => c.CourseId, courseId.Trim());
        await _context.Courses.UpdateOneAsync(filter,
            Builders<Course>.Update.Set(c => c.IsHidden, isHidden));

        course.IsHidden = isHidden;
        return (true, null, MapToDetailResponse(course));
    }

    public async Task<(bool Success, string? Error)> DeleteCourseAsync(string courseId)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            return (false, "Mã khóa học không hợp lệ.");

        var id = courseId.Trim();
        var result = await _context.Courses.DeleteOneAsync(c => c.CourseId == id);
        if (result.DeletedCount == 0)
            return (false, "Không tìm thấy khóa học.");

        await _context.Quizzes.DeleteManyAsync(q => q.CourseId == id);
        await _context.QuizAttempts.DeleteManyAsync(a => a.CourseId == id);
        await _context.PracticeSubmissions.DeleteManyAsync(s => s.CourseId == id);
        // Xóa file trên Cloudinary (theo folder khóa) + bản ghi DB
        await _courseFileService.DeleteAllCourseFilesAsync(id);
        await _context.LearningProgresses.DeleteManyAsync(p => p.CourseId == id);
        await _context.CourseRegistrations.DeleteManyAsync(r => r.CourseId == id);
        await _context.LiveSessions.DeleteManyAsync(s => s.CourseId == id);

        // Gỡ CourseId khỏi danh sách đăng ký của học viên
        var usersWithCourse = await _context.Users
            .Find(u => u.EnrolledCourseIds.Contains(id))
            .ToListAsync();

        foreach (var user in usersWithCourse)
        {
            user.EnrolledCourseIds.Remove(id);
            if (user.CurrentCourseId == id)
                user.CurrentCourseId = null;

            await _context.Users.ReplaceOneAsync(u => u.Id == user.Id, user);
        }

        return (true, null);
    }

    /// <param name="courseId">Mã khóa học do Admin nhập (Course.CourseId), không phải MongoDB _id.</param>
    /// <summary>
    /// Kiểm tra quyền xem chi tiết khóa học: Admin xem mọi khóa, Student chỉ xem khóa đã đăng ký.
    /// </summary>
    public async Task<bool> CanAccessCourseAsync(string courseId, string userId, string role)
    {
        if (role == Roles.Admin)
            return true;

        if (role != Roles.Student || string.IsNullOrEmpty(userId))
            return false;

        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        // EnrolledCourseIds lưu mã CourseId (không phải _id)
        return user is not null && user.EnrolledCourseIds.Contains(courseId.Trim());
    }

    public async Task<List<LessonDto>?> GetLessonsWithContentAsync(string courseId, string userId, string role)
    {
        if (role == Roles.Student)
        {
            var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
            // EnrolledCourseIds lưu mã CourseId (không phải _id)
            if (user is null || !user.EnrolledCourseIds.Contains(courseId))
                return null;
        }
        else if (role != Roles.Admin)
        {
            return null;
        }

        var course = await _context.Courses.Find(c => c.CourseId == courseId).FirstOrDefaultAsync();
        if (course is null)
            return null;

        return LessonTree.OrderByTree(course.Lessons)
            .Select(l => l.ToDto())
            .ToList();
    }

    /// <summary>
    /// Các field bài học bị loại khỏi danh sách khóa học — danh sách chỉ cần đếm số bài,
    /// nên mỗi bài chỉ giữ lại LessonId để MongoDB không phải đọc / truyền dữ liệu thừa.
    /// </summary>
    internal static readonly string[] SummaryExcludedLessonFields =
    [
        "Lessons.Title",
        "Lessons.Content",
        "Lessons.Order",
        "Lessons.ParentLessonId",
        "Lessons.TitleStyle",
        "Lessons.Vocabularies"
    ];

    internal static readonly ProjectionDefinition<Course> SummaryProjection =
        Builders<Course>.Projection.Combine(
            SummaryExcludedLessonFields.Select(f => Builders<Course>.Projection.Exclude(f)));

    internal static CourseResponse MapToSummaryResponse(Course course) =>
        new(
            course.CourseId,
            course.Id,
            course.Title,
            course.Description,
            course.Lecturer,
            course.Duration,
            course.Price,
            course.IsHidden,
            course.Lessons?.Count ?? 0,
            course.ImageBase64 ?? string.Empty,
            course.SalePrice);

    private static CourseDetailResponse MapToDetailResponse(Course course) =>
        new(
            course.CourseId,
            course.Id,
            course.Title,
            course.Description,
            course.Lecturer,
            course.Duration,
            course.Price,
            course.IsHidden,
            LessonTree.OrderByTree(course.Lessons)
                .Select(l => l.ToDto())
                .ToList(),
            course.ImageBase64 ?? string.Empty,
            course.SalePrice);

    /// <summary>Giá gốc ≥ 0; giá khuyến mãi (nếu có) phải ≥ 0 và nhỏ hơn giá gốc.</summary>
    private static string? ValidatePrices(decimal price, decimal? salePrice)
    {
        if (price < 0)
            return "Giá gốc không được âm.";
        if (salePrice is { } sale && (sale < 0 || sale >= price))
            return "Giá khuyến mãi phải lớn hơn hoặc bằng 0 và nhỏ hơn giá gốc.";
        return null;
    }

    // ── Ảnh đại diện khóa học (data URL base64) ──
    private const int MaxImageBytes = 1024 * 1024; // 1 MB sau khi giải mã
    private static readonly Regex ImageDataUrlRegex =
        new(@"^data:image/(jpeg|png|webp);base64,(?<data>[A-Za-z0-9+/=]+)$", RegexOptions.Compiled);

    /// <summary>
    /// Kiểm tra ảnh base64: null/rỗng = không có ảnh; ngược lại phải là data URL jpeg/png/webp, tối đa 1 MB.
    /// </summary>
    private static (bool Ok, string? Error, string Image) NormalizeImage(string? imageBase64)
    {
        if (string.IsNullOrWhiteSpace(imageBase64))
            return (true, null, string.Empty);

        var value = imageBase64.Trim();
        var match = ImageDataUrlRegex.Match(value);
        if (!match.Success)
            return (false, "Ảnh đại diện không hợp lệ. Chỉ chấp nhận JPG, PNG hoặc WEBP.", string.Empty);

        var data = match.Groups["data"].Value;
        var padding = data.EndsWith("==") ? 2 : data.EndsWith('=') ? 1 : 0;
        var byteLength = data.Length / 4 * 3 - padding;
        if (byteLength > MaxImageBytes)
            return (false, "Ảnh đại diện vượt quá 1 MB. Vui lòng chọn ảnh nhỏ hơn.", string.Empty);

        if (!Convert.TryFromBase64String(data, new byte[byteLength + 3], out _))
            return (false, "Dữ liệu ảnh base64 bị lỗi.", string.Empty);

        return (true, null, value);
    }
}
