using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface ICourseService
{
    Task<CourseDetailResponse> CreateCourseAsync(CreateCourseRequest request);
    Task<List<CourseResponse>> GetAllCoursesAsync();
    Task<List<LessonDto>?> GetLessonsWithContentAsync(string courseId, string userId, string role);
}

public class CourseService : ICourseService
{
    private readonly IMongoDbContext _context;

    public CourseService(IMongoDbContext context)
    {
        _context = context;
    }

    public async Task<CourseDetailResponse> CreateCourseAsync(CreateCourseRequest request)
    {
        var course = new Course
        {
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
        return MapToDetailResponse(course);
    }

    public async Task<List<CourseResponse>> GetAllCoursesAsync()
    {
        var courses = await _context.Courses.Find(_ => true).ToListAsync();
        return courses.Select(MapToSummaryResponse).ToList();
    }

    public async Task<List<LessonDto>?> GetLessonsWithContentAsync(string courseId, string userId, string role)
    {
        if (role == Roles.Student)
        {
            var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
            if (user is null || !user.EnrolledCourseIds.Contains(courseId))
                return null;
        }
        else if (role != Roles.Admin)
        {
            return null;
        }

        var course = await _context.Courses.Find(c => c.Id == courseId).FirstOrDefaultAsync();
        if (course is null)
            return null;

        return course.Lessons
            .OrderBy(l => l.Order)
            .Select(l => new LessonDto(l.LessonId, l.Title, l.Content, l.Order))
            .ToList();
    }

    private static CourseResponse MapToSummaryResponse(Course course) =>
        new(
            course.Id,
            course.Title,
            course.Description,
            course.Lecturer,
            course.Duration,
            course.Price,
            course.Lessons
                .OrderBy(l => l.Order)
                .Select(l => new LessonSummaryDto(l.LessonId, l.Title, l.Order))
                .ToList());

    private static CourseDetailResponse MapToDetailResponse(Course course) =>
        new(
            course.Id,
            course.Title,
            course.Description,
            course.Lecturer,
            course.Duration,
            course.Price,
            course.Lessons
                .OrderBy(l => l.Order)
                .Select(l => new LessonDto(l.LessonId, l.Title, l.Content, l.Order))
                .ToList());
}
