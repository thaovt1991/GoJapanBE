using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IUserService
{
    Task<(bool Success, string? Error, AuthResponse? Response)> RegisterAsync(RegisterRequest request);
    Task<(bool Success, string? Error, AuthResponse? Response)> LoginAsync(LoginRequest request);
    Task<User?> GetByIdAsync(string userId);
    Task<bool> EnrollCourseAsync(string userId, string courseId);
    Task<List<CourseDetailResponse>> GetEnrolledCoursesAsync(string userId);
}

public class UserService : IUserService
{
    private readonly IMongoDbContext _context;

    public UserService(IMongoDbContext context)
    {
        _context = context;
    }

    public async Task<(bool Success, string? Error, AuthResponse? Response)> RegisterAsync(RegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            return (false, "Username và mật khẩu không được để trống.", null);

        var existing = await _context.Users
            .Find(u => u.Username == request.Username)
            .FirstOrDefaultAsync();

        if (existing is not null)
            return (false, "Username đã tồn tại.", null);

        var user = new User
        {
            Username = request.Username.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = Roles.Student,
            CreatedAt = DateTime.UtcNow
        };

        await _context.Users.InsertOneAsync(user);

        return (true, null, null);
    }

    public async Task<(bool Success, string? Error, AuthResponse? Response)> LoginAsync(LoginRequest request)
    {
        var user = await _context.Users
            .Find(u => u.Username == request.Username)
            .FirstOrDefaultAsync();

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return (false, "Username hoặc mật khẩu không đúng.", null);

        return (true, null, new AuthResponse(string.Empty, user.Id, user.Username, user.Role));
    }

    public async Task<User?> GetByIdAsync(string userId)
    {
        return await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
    }

    public async Task<bool> EnrollCourseAsync(string userId, string courseId)
    {
        var courseExists = await _context.Courses
            .Find(c => c.Id == courseId)
            .AnyAsync();

        if (!courseExists)
            return false;

        var filter = Builders<User>.Filter.Eq(u => u.Id, userId);
        var update = Builders<User>.Update.AddToSet(u => u.EnrolledCourseIds, courseId);
        var result = await _context.Users.UpdateOneAsync(filter, update);

        return result.IsAcknowledged;
    }

    public async Task<List<CourseDetailResponse>> GetEnrolledCoursesAsync(string userId)
    {
        var pipeline = new[]
        {
            new BsonDocument("$match", new BsonDocument("_id", new ObjectId(userId))),
            new BsonDocument("$lookup", new BsonDocument
            {
                { "from", "courses" },
                { "let", new BsonDocument("courseIds", "$EnrolledCourseIds") },
                { "pipeline", new BsonArray
                    {
                        new BsonDocument("$match", new BsonDocument("$expr",
                            new BsonDocument("$in", new BsonArray
                            {
                                new BsonDocument("$toString", "$_id"),
                                "$$courseIds"
                            })))
                    }
                },
                { "as", "enrolledCourses" }
            }),
            new BsonDocument("$unwind", new BsonDocument
            {
                { "path", "$enrolledCourses" },
                { "preserveNullAndEmptyArrays", false }
            }),
            new BsonDocument("$replaceRoot", new BsonDocument("newRoot", "$enrolledCourses"))
        };

        var courses = await _context.Users
            .Aggregate<Course>(pipeline)
            .ToListAsync();

        return courses.Select(MapToDetailResponse).ToList();
    }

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
