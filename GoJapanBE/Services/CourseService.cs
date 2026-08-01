using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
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
}

public class CourseService : ICourseService
{
    private readonly IMongoDbContext _context;

    public CourseService(IMongoDbContext context)
    {
        _context = context;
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

        var course = new Course
        {
            CourseId = courseId,
            Title = request.Title,
            Description = request.Description,
            Lecturer = request.Lecturer,
            Duration = request.Duration,
            Price = request.Price,
            Lessons = request.Lessons
                .Select(l => new Lesson
                {
                    LessonId = Guid.NewGuid().ToString(),
                    Title = l.Title,
                    Content = l.Content,
                    Order = l.Order
                })
                .OrderBy(l => l.Order)
                .ToList()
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

        var courses = await _context.Courses.Find(filter).ToListAsync();
        return courses.Select(MapToSummaryResponse).ToList();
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

        var course = await _context.Courses
            .Find(c => c.CourseId == courseId.Trim())
            .FirstOrDefaultAsync();

        if (course is null)
            return (false, "Không tìm thấy khóa học.", null);

        // ── Cập nhật thông tin cơ bản (CourseId không đổi — tránh lệch EnrolledCourseIds) ──
        var updatedLessons = request.Lessons
            .Select(l => new Lesson
            {
                // Giữ LessonId cũ nếu có, tạo mới cho bài học thêm mới
                LessonId = string.IsNullOrWhiteSpace(l.LessonId)
                    ? Guid.NewGuid().ToString()
                    : l.LessonId.Trim(),
                Title = l.Title.Trim(),
                Content = l.Content.Trim(),
                Order = l.Order
            })
            .OrderBy(l => l.Order)
            .ToList();

        var filter = Builders<Course>.Filter.Eq(c => c.CourseId, courseId.Trim());
        var update = Builders<Course>.Update
            .Set(c => c.Title, request.Title.Trim())
            .Set(c => c.Description, request.Description.Trim())
            .Set(c => c.Lecturer, request.Lecturer.Trim())
            .Set(c => c.Duration, request.Duration.Trim())
            .Set(c => c.Price, request.Price)
            .Set(c => c.IsHidden, request.IsHidden)
            .Set(c => c.Lessons, updatedLessons);

        await _context.Courses.UpdateOneAsync(filter, update);

        course.Title = request.Title.Trim();
        course.Description = request.Description.Trim();
        course.Lecturer = request.Lecturer.Trim();
        course.Duration = request.Duration.Trim();
        course.Price = request.Price;
        course.IsHidden = request.IsHidden;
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
        await _context.CourseFiles.DeleteManyAsync(f => f.CourseId == id);
        await _context.LearningProgresses.DeleteManyAsync(p => p.CourseId == id);
        await _context.CourseRegistrations.DeleteManyAsync(r => r.CourseId == id);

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

        return course.Lessons
            .OrderBy(l => l.Order)
            .Select(l => new LessonDto(l.LessonId, l.Title, l.Content, l.Order))
            .ToList();
    }

    private static CourseResponse MapToSummaryResponse(Course course) =>
        new(
            course.CourseId,
            course.Id,
            course.Title,
            course.Description,
            course.Lecturer,
            course.Duration,
            course.Price,
            course.IsHidden,
            course.Lessons
                .OrderBy(l => l.Order)
                .Select(l => new LessonSummaryDto(l.LessonId, l.Title, l.Order))
                .ToList());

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
            course.Lessons
                .OrderBy(l => l.Order)
                .Select(l => new LessonDto(l.LessonId, l.Title, l.Content, l.Order))
                .ToList());
}
