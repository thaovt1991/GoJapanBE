using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IProgressService
{
    Task<(bool Success, string? Error, LearningProgressDto? Progress)> GetOrCreateProgressAsync(
        string userId, string courseId, string role);
    Task<(bool Success, string? Error, LearningProgressDto? Progress)> UpdateCurrentLessonAsync(
        string userId, string courseId, string lessonId, string role);
    Task<(bool Success, string? Error, LearningProgressDto? Progress)> CompleteLessonAsync(
        string userId, string courseId, string lessonId, string role);
    Task<List<StudentCourseProgressDto>> GetStudentCourseProgressesAsync(string studentId);
}

public class ProgressService : IProgressService
{
    private readonly IMongoDbContext _context;

    public ProgressService(IMongoDbContext context)
    {
        _context = context;
    }

    public async Task<(bool Success, string? Error, LearningProgressDto? Progress)> GetOrCreateProgressAsync(
        string userId,
        string courseId,
        string role)
    {
        var course = await FindCourseAsync(courseId);
        if (course is null)
            return (false, "Khóa học không tồn tại.", null);

        if (!await CanAccessCourseAsync(userId, courseId, role))
            return (false, "Bạn chưa đăng ký khóa học này.", null);

        var progress = await _context.LearningProgresses
            .Find(p => p.UserId == userId && p.CourseId == courseId.Trim())
            .FirstOrDefaultAsync();

        // ── Chưa có bản ghi tiến độ → khởi tạo với bài học đầu tiên ──
        if (progress is null)
        {
            var firstLesson = LessonTree.OrderByTree(course.Lessons).FirstOrDefault();
            progress = new LearningProgress
            {
                UserId = userId,
                CourseId = courseId.Trim(),
                CurrentLessonId = firstLesson?.LessonId ?? string.Empty,
                CompletedLessonIds = [],
                ProgressPercentage = 0,
                UpdatedAt = DateTime.UtcNow
            };

            await _context.LearningProgresses.InsertOneAsync(progress);
        }

        return (true, null, MapToDto(progress, course));
    }

    public async Task<(bool Success, string? Error, LearningProgressDto? Progress)> UpdateCurrentLessonAsync(
        string userId,
        string courseId,
        string lessonId,
        string role)
    {
        if (string.IsNullOrWhiteSpace(lessonId))
            return (false, "LessonId không hợp lệ.", null);

        var course = await FindCourseAsync(courseId);
        if (course is null)
            return (false, "Khóa học không tồn tại.", null);

        if (!course.Lessons.Any(l => l.LessonId == lessonId))
            return (false, "Bài học không thuộc khóa học này.", null);

        if (!await CanAccessCourseAsync(userId, courseId, role))
            return (false, "Bạn chưa đăng ký khóa học này.", null);

        var progress = await GetOrInsertProgressAsync(userId, courseId, course);
        if (progress is null)
            return (false, "Không thể khởi tạo tiến độ.", null);

        // ── Cập nhật bookmark bài học hiện tại ──
        var filter = Builders<LearningProgress>.Filter.Eq(p => p.Id, progress.Id);
        var update = Builders<LearningProgress>.Update
            .Set(p => p.CurrentLessonId, lessonId)
            .Set(p => p.UpdatedAt, DateTime.UtcNow);

        await _context.LearningProgresses.UpdateOneAsync(filter, update);

        progress.CurrentLessonId = lessonId;
        progress.UpdatedAt = DateTime.UtcNow;

        return (true, null, MapToDto(progress, course));
    }

    public async Task<(bool Success, string? Error, LearningProgressDto? Progress)> CompleteLessonAsync(
        string userId,
        string courseId,
        string lessonId,
        string role)
    {
        if (string.IsNullOrWhiteSpace(lessonId))
            return (false, "LessonId không hợp lệ.", null);

        var course = await FindCourseAsync(courseId);
        if (course is null)
            return (false, "Khóa học không tồn tại.", null);

        if (!course.Lessons.Any(l => l.LessonId == lessonId))
            return (false, "Bài học không thuộc khóa học này.", null);

        if (!await CanAccessCourseAsync(userId, courseId, role))
            return (false, "Bạn chưa đăng ký khóa học này.", null);

        var progress = await GetOrInsertProgressAsync(userId, courseId, course);
        if (progress is null)
            return (false, "Không thể khởi tạo tiến độ.", null);

        // ── $addToSet: thêm LessonId vào CompletedLessonIds (không trùng lặp) ──
        var filter = Builders<LearningProgress>.Filter.Eq(p => p.Id, progress.Id);
        var update = Builders<LearningProgress>.Update
            .AddToSet(p => p.CompletedLessonIds, lessonId)
            .Set(p => p.UpdatedAt, DateTime.UtcNow);

        await _context.LearningProgresses.UpdateOneAsync(filter, update);

        // ── Tính lại phần trăm tiến độ sau khi thêm bài hoàn thành ──
        if (!progress.CompletedLessonIds.Contains(lessonId))
            progress.CompletedLessonIds.Add(lessonId);

        var totalLessons = course.Lessons.Count;
        var percentage = CalculatePercentage(progress.CompletedLessonIds.Count, totalLessons);

        var percentageUpdate = Builders<LearningProgress>.Update
            .Set(p => p.ProgressPercentage, percentage);

        await _context.LearningProgresses.UpdateOneAsync(filter, percentageUpdate);

        progress.ProgressPercentage = percentage;
        progress.UpdatedAt = DateTime.UtcNow;

        return (true, null, MapToDto(progress, course));
    }

    public async Task<List<StudentCourseProgressDto>> GetStudentCourseProgressesAsync(string studentId)
    {
        // ── Lấy tất cả tiến độ của học viên, kết hợp thông tin khóa học ──
        var progresses = await _context.LearningProgresses
            .Find(p => p.UserId == studentId)
            .ToListAsync();

        var result = new List<StudentCourseProgressDto>();

        foreach (var progress in progresses)
        {
            var course = await _context.Courses
                .Find(c => c.CourseId == progress.CourseId)
                .FirstOrDefaultAsync();

            if (course is null) continue;

            var currentLessonTitle = course.Lessons
                .FirstOrDefault(l => l.LessonId == progress.CurrentLessonId)?.Title;

            result.Add(new StudentCourseProgressDto(
                progress.CourseId,
                course.Title,
                progress.CurrentLessonId,
                currentLessonTitle,
                progress.ProgressPercentage,
                course.Lessons.Count,
                progress.CompletedLessonIds.Count,
                progress.UpdatedAt));
        }

        return result.OrderByDescending(p => p.UpdatedAt).ToList();
    }

    private async Task<LearningProgress?> GetOrInsertProgressAsync(
        string userId,
        string courseId,
        Course course)
    {
        var progress = await _context.LearningProgresses
            .Find(p => p.UserId == userId && p.CourseId == courseId.Trim())
            .FirstOrDefaultAsync();

        if (progress is not null) return progress;

        var firstLesson = LessonTree.OrderByTree(course.Lessons).FirstOrDefault();
        progress = new LearningProgress
        {
            UserId = userId,
            CourseId = courseId.Trim(),
            CurrentLessonId = firstLesson?.LessonId ?? string.Empty,
            CompletedLessonIds = [],
            ProgressPercentage = 0,
            UpdatedAt = DateTime.UtcNow
        };

        await _context.LearningProgresses.InsertOneAsync(progress);
        return progress;
    }

    private async Task<Course?> FindCourseAsync(string courseId) =>
        await _context.Courses.Find(c => c.CourseId == courseId.Trim()).FirstOrDefaultAsync();

    /// <summary>Student phải enrolled; Admin được truy cập mọi khóa.</summary>
    private async Task<bool> CanAccessCourseAsync(string userId, string courseId, string role)
    {
        if (role == Roles.Admin) return true;

        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        return user is not null && user.EnrolledCourseIds.Contains(courseId.Trim());
    }

    /// <summary>Công thức: (Số bài đã hoàn thành / Tổng số bài) * 100</summary>
    private static int CalculatePercentage(int completedCount, int totalLessons)
    {
        if (totalLessons <= 0) return 0;
        return (int)Math.Round(completedCount * 100.0 / totalLessons);
    }

    private static LearningProgressDto MapToDto(LearningProgress progress, Course course)
    {
        var currentLessonTitle = course.Lessons
            .FirstOrDefault(l => l.LessonId == progress.CurrentLessonId)?.Title;

        return new LearningProgressDto(
            progress.Id,
            progress.UserId,
            progress.CourseId,
            progress.CurrentLessonId,
            currentLessonTitle,
            progress.CompletedLessonIds,
            progress.ProgressPercentage,
            course.Lessons.Count,
            progress.UpdatedAt);
    }
}
