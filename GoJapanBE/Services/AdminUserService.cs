using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IAdminUserService
{
    Task<PagedResult<StudentSummaryDto>> GetStudentsAsync(StudentListQuery query);
    Task<StudentDetailDto?> GetStudentDetailAsync(string studentId);
    Task<(bool Success, string? Error)> UpdateStudentAsync(string studentId, UpdateStudentRequest request);
    Task<(bool Success, string? Error)> ToggleStatusAsync(string studentId, ToggleStudentStatusRequest request);
    Task<(bool Success, string? Error)> AssignCourseAsync(string studentId, AssignCourseRequest request);
    Task<(bool Success, string? Error)> ResetPasswordAsync(string studentId, string newPassword);
}

public class AdminUserService : IAdminUserService
{
    private readonly IMongoDbContext _context;

    public AdminUserService(IMongoDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<StudentSummaryDto>> GetStudentsAsync(StudentListQuery query)
    {
        // ── Chuẩn hóa tham số phân trang để tránh Skip/Limit âm hoặc quá lớn ──
        var pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
        var pageSize = query.PageSize < 1 ? 10 : Math.Min(query.PageSize, 100);

        // ── Xây dựng bộ lọc MongoDB theo từng điều kiện ──
        // Chỉ lấy user có Role = Student (loại trừ Admin khỏi danh sách quản lý)
        var filterBuilder = Builders<User>.Filter;
        var filters = new List<FilterDefinition<User>>
        {
            filterBuilder.Eq(u => u.Role, Roles.Student)
        };

        // Tìm kiếm theo Tên / Email / Số điện thoại (không phân biệt hoa thường)
        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            var regex = new BsonRegularExpression(term, "i");
            filters.Add(filterBuilder.Or(
                filterBuilder.Regex(u => u.FullName, regex),
                filterBuilder.Regex(u => u.Email, regex),
                filterBuilder.Regex(u => u.PhoneNumber, regex),
                filterBuilder.Regex(u => u.Username, regex)
            ));
        }

        // Lọc theo trạng thái kích hoạt OTP (IsVerified)
        if (query.IsVerified.HasValue)
            filters.Add(filterBuilder.Eq(u => u.IsVerified, query.IsVerified.Value));

        // Lọc theo trạng thái hoạt động realtime (IsOnline — đồng bộ qua SignalR)
        if (query.IsOnline.HasValue)
            filters.Add(filterBuilder.Eq(u => u.IsOnline, query.IsOnline.Value));

        var combinedFilter = filterBuilder.And(filters);

        // ── Đếm tổng bản ghi trước khi phân trang (dùng cho UI pagination) ──
        var totalCount = (int)await _context.Users.CountDocumentsAsync(combinedFilter);

        // ── Truy vấn danh sách với Skip/Limit ──
        var students = await _context.Users
            .Find(combinedFilter)
            .SortByDescending(u => u.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        var items = students.Select(u => new StudentSummaryDto(
            u.Id,
            u.Username,
            u.FullName,
            u.DateOfBirth,
            u.Email,
            u.PhoneNumber,
            u.IsVerified,
            u.IsLocked,
            u.IsOnline,
            u.EnrolledCourseIds?.Count ?? 0,
            u.CreatedAt
        )).ToList();

        return new PagedResult<StudentSummaryDto>(items, totalCount, pageNumber, pageSize);
    }

    public async Task<StudentDetailDto?> GetStudentDetailAsync(string studentId)
    {
        if (string.IsNullOrWhiteSpace(studentId) || !ObjectId.TryParse(studentId, out _))
            return null;

        // ── Aggregation Pipeline: $match → $lookup khóa học từ mảng EnrolledCourseIds ──
        // Mảng EnrolledCourseIds lưu mã CourseId do Admin nhập; so khớp với trường CourseId trong courses
        var pipeline = new[]
        {
            new BsonDocument("$match", new BsonDocument
            {
                { "_id", new ObjectId(studentId) },
                { "Role", Roles.Student }
            }),
            new BsonDocument("$lookup", new BsonDocument
            {
                { "from", "courses" },
                { "let", new BsonDocument("courseIds", "$EnrolledCourseIds") },
                { "pipeline", new BsonArray
                    {
                        new BsonDocument("$match", new BsonDocument("$expr",
                            new BsonDocument("$in", new BsonArray
                            {
                                "$CourseId",
                                "$$courseIds"
                            })))
                    }
                },
                { "as", "enrolledCourses" }
            }),
            // ── $lookup tiến độ học tập + khóa học để Admin xem chi tiết ──
            new BsonDocument("$lookup", new BsonDocument
            {
                { "from", "LearningProgresses" },
                { "let", new BsonDocument("userId", new BsonDocument("$toString", "$_id")) },
                { "pipeline", new BsonArray
                    {
                        new BsonDocument("$match", new BsonDocument("$expr",
                            new BsonDocument("$eq", new BsonArray { "$UserId", "$$userId" }))),
                        new BsonDocument("$lookup", new BsonDocument
                        {
                            { "from", "courses" },
                            { "localField", "CourseId" },
                            { "foreignField", "CourseId" },
                            { "as", "courseInfo" }
                        }),
                        new BsonDocument("$unwind", new BsonDocument
                        {
                            { "path", "$courseInfo" },
                            { "preserveNullAndEmptyArrays", true }
                        })
                    }
                },
                { "as", "courseProgresses" }
            })
        };

        var result = await _context.Users
            .Aggregate<BsonDocument>(pipeline)
            .FirstOrDefaultAsync();

        if (result is null)
            return null;

        // ── Parse kết quả aggregation sang DTO ──
        var enrolledCourses = result.Contains("enrolledCourses") && result["enrolledCourses"].IsBsonArray
            ? result["enrolledCourses"].AsBsonArray
                .Select(c =>
                {
                    var doc = c.AsBsonDocument;
                    return new EnrolledCourseSummaryDto(
                        doc.Contains("CourseId") ? doc["CourseId"].AsString : string.Empty,
                        doc.Contains("Title") ? doc["Title"].AsString : string.Empty,
                        doc.Contains("Lecturer") ? doc["Lecturer"].AsString : string.Empty,
                        doc.Contains("Duration") ? doc["Duration"].AsString : string.Empty,
                        doc.Contains("Price") ? doc["Price"].ToDecimal() : 0m,
                        doc.Contains("SalePrice") && doc["SalePrice"].IsNumeric ? doc["SalePrice"].ToDecimal() : null);
                })
                .ToList()
            : [];

        // ── Parse tiến độ học tập từ $lookup LearningProgresses + courses ──
        var courseProgresses = result.Contains("courseProgresses") && result["courseProgresses"].IsBsonArray
            ? result["courseProgresses"].AsBsonArray
                .Select(p =>
                {
                    var doc = p.AsBsonDocument;
                    var courseInfo = doc.Contains("courseInfo") && doc["courseInfo"].IsBsonDocument
                        ? doc["courseInfo"].AsBsonDocument
                        : null;

                    var courseTitle = courseInfo?.GetValue("Title", "").AsString ?? string.Empty;
                    var currentLessonId = doc.Contains("CurrentLessonId") ? doc["CurrentLessonId"].AsString : null;
                    string? currentLessonTitle = null;

                    if (courseInfo?.Contains("Lessons") == true && courseInfo["Lessons"].IsBsonArray && currentLessonId is not null)
                    {
                        currentLessonTitle = courseInfo["Lessons"].AsBsonArray
                            .Select(l => l.AsBsonDocument)
                            .FirstOrDefault(l => l.GetValue("LessonId", "").AsString == currentLessonId)?
                            .GetValue("Title", "").AsString;
                    }

                    var totalLessons = courseInfo?.Contains("Lessons") == true && courseInfo["Lessons"].IsBsonArray
                        ? courseInfo["Lessons"].AsBsonArray.Count
                        : 0;

                    var completedCount = doc.Contains("CompletedLessonIds") && doc["CompletedLessonIds"].IsBsonArray
                        ? doc["CompletedLessonIds"].AsBsonArray.Count
                        : 0;

                    return new StudentCourseProgressDto(
                        doc.GetValue("CourseId", "").AsString,
                        courseTitle,
                        currentLessonId,
                        currentLessonTitle,
                        doc.GetValue("ProgressPercentage", 0).AsInt32,
                        totalLessons,
                        completedCount,
                        doc.Contains("UpdatedAt") && !doc["UpdatedAt"].IsBsonNull
                            ? doc["UpdatedAt"].ToUniversalTime()
                            : null);
                })
                .OrderByDescending(p => p.UpdatedAt)
                .ToList()
            : [];

        return new StudentDetailDto(
            result["_id"].AsObjectId.ToString(),
            result.GetValue("Username", "").AsString,
            result.GetValue("FullName", "").AsString,
            result.GetValue("DateOfBirth", DateTime.MinValue).ToUniversalTime(),
            result.GetValue("Gender", "").AsString,
            result.GetValue("Email", "").AsString,
            result.GetValue("PhoneNumber", "").AsString,
            result.GetValue("IsVerified", false).AsBoolean,
            result.GetValue("IsLocked", false).AsBoolean,
            result.GetValue("IsOnline", false).AsBoolean,
            result.GetValue("LoginCount", 0).AsInt32,
            result.Contains("LastLoginAt") && !result["LastLoginAt"].IsBsonNull
                ? result["LastLoginAt"].ToUniversalTime()
                : null,
            result.GetValue("CreatedAt", DateTime.UtcNow).ToUniversalTime(),
            enrolledCourses,
            courseProgresses);
    }

    public async Task<(bool Success, string? Error)> UpdateStudentAsync(
        string studentId,
        UpdateStudentRequest request)
    {
        if (string.IsNullOrWhiteSpace(studentId) || !ObjectId.TryParse(studentId, out _))
            return (false, "Id học viên không hợp lệ.");

        if (string.IsNullOrWhiteSpace(request.FullName))
            return (false, "Họ và tên không được để trống.");

        if (request.DateOfBirth == default)
            return (false, "Ngày sinh không hợp lệ.");

        if (string.IsNullOrWhiteSpace(request.Gender))
            return (false, "Giới tính không được để trống.");

        // ── Kiểm tra học viên tồn tại và đúng Role ──
        var student = await FindStudentAsync(studentId);
        if (student is null)
            return (false, "Không tìm thấy học viên.");

        // ── Cập nhật các trường cơ bản bằng UpdateOneAsync (không ghi đè toàn bộ document) ──
        var filter = Builders<User>.Filter.Eq(u => u.Id, studentId);
        var update = Builders<User>.Update
            .Set(u => u.FullName, request.FullName.Trim())
            .Set(u => u.DateOfBirth, request.DateOfBirth.ToUniversalTime())
            .Set(u => u.Gender, request.Gender.Trim())
            .Set(u => u.Email, request.Email?.Trim() ?? string.Empty)
            .Set(u => u.PhoneNumber, request.PhoneNumber?.Trim() ?? string.Empty);

        var result = await _context.Users.UpdateOneAsync(filter, update);
        return result.MatchedCount == 0
            ? (false, "Không tìm thấy học viên.")
            : (true, null);
    }

    public async Task<(bool Success, string? Error)> ToggleStatusAsync(
        string studentId,
        ToggleStudentStatusRequest request)
    {
        if (string.IsNullOrWhiteSpace(studentId) || !ObjectId.TryParse(studentId, out _))
            return (false, "Id học viên không hợp lệ.");

        if (string.IsNullOrWhiteSpace(request.Action))
            return (false, "Hành động không hợp lệ.");

        var student = await FindStudentAsync(studentId);
        if (student is null)
            return (false, "Không tìm thấy học viên.");

        var filter = Builders<User>.Filter.Eq(u => u.Id, studentId);
        UpdateDefinition<User> update;

        // ── Xử lý từng loại hành động thay đổi trạng thái ──
        switch (request.Action.Trim().ToLowerInvariant())
        {
            case "lock":
                // Khóa tài khoản — học viên không thể đăng nhập
                update = Builders<User>.Update.Set(u => u.IsLocked, true);
                break;

            case "unlock":
                // Mở khóa tài khoản
                update = Builders<User>.Update.Set(u => u.IsLocked, false);
                break;

            case "verify":
                // Kích hoạt thủ công — bypass OTP, đồng thời xóa OTP tạm trong DB
                update = Builders<User>.Update
                    .Set(u => u.IsVerified, true)
                    .Set(u => u.VerificationOtp, string.Empty)
                    .Unset(u => u.OtpExpiryTime);
                break;

            default:
                return (false, "Hành động không hợp lệ. Chỉ chấp nhận: lock, unlock, verify.");
        }

        await _context.Users.UpdateOneAsync(filter, update);
        return (true, null);
    }

    public async Task<(bool Success, string? Error)> AssignCourseAsync(
        string studentId,
        AssignCourseRequest request)
    {
        if (string.IsNullOrWhiteSpace(studentId) || !ObjectId.TryParse(studentId, out _))
            return (false, "Id học viên không hợp lệ.");

        if (string.IsNullOrWhiteSpace(request.CourseId))
            return (false, "Mã khóa học (CourseId) không hợp lệ.");

        var student = await FindStudentAsync(studentId);
        if (student is null)
            return (false, "Không tìm thấy học viên.");

        // ── Kiểm tra khóa học tồn tại theo mã CourseId (không dùng MongoDB _id) ──
        var course = await _context.Courses
            .Find(c => c.CourseId == request.CourseId.Trim())
            .FirstOrDefaultAsync();

        if (course is null)
            return (false, "Khóa học không tồn tại.");

        // ── $addToSet: thêm mã CourseId vào mảng EnrolledCourseIds nếu chưa có ──
        var filter = Builders<User>.Filter.Eq(u => u.Id, studentId);
        var update = Builders<User>.Update.AddToSet(u => u.EnrolledCourseIds, course.CourseId);

        var result = await _context.Users.UpdateOneAsync(filter, update);
        return result.IsAcknowledged
            ? (true, null)
            : (false, "Không thể gán khóa học.");
    }

    /// <summary>Admin đặt lại mật khẩu cho học viên (lưu BCrypt hash của mật khẩu mới).</summary>
    public async Task<(bool Success, string? Error)> ResetPasswordAsync(string studentId, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(studentId) || !ObjectId.TryParse(studentId, out _))
            return (false, "Id học viên không hợp lệ.");

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
            return (false, "Mật khẩu mới phải có tối thiểu 6 ký tự.");

        var student = await FindStudentAsync(studentId);
        if (student is null)
            return (false, "Không tìm thấy học viên.");

        var filter = Builders<User>.Filter.Eq(u => u.Id, studentId);
        var update = Builders<User>.Update.Set(u => u.PasswordHash, BCrypt.Net.BCrypt.HashPassword(newPassword));
        await _context.Users.UpdateOneAsync(filter, update);

        return (true, null);
    }

    /// <summary>Tìm học viên theo Id, chỉ trả về nếu Role = Student.</summary>
    private async Task<User?> FindStudentAsync(string studentId)
    {
        return await _context.Users
            .Find(u => u.Id == studentId && u.Role == Roles.Student)
            .FirstOrDefaultAsync();
    }
}
