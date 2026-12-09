using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface ILiveSessionService
{
    // ── Admin ──
    Task<List<AdminLiveSessionDto>> ListAdminAsync(DateTime from, DateTime to, string? courseId);
    Task<(bool Success, string? Error, List<AdminLiveSessionDto>? Sessions)> CreateAsync(CreateLiveSessionsRequest request);
    Task<(bool Success, string? Error, AdminLiveSessionDto? Session)> UpdateAsync(string id, UpdateLiveSessionRequest request);
    Task<(bool Success, string? Error)> SetCancelledAsync(string id, bool cancelled);
    Task<(bool Success, string? Error, long DeletedCount)> DeleteAsync(string id, bool wholeSeries);
    Task<List<LiveSessionAttendeeDto>?> GetAttendeesAsync(string id);

    // ── Học viên ──
    Task<List<StudentLiveSessionDto>> ListForStudentAsync(string userId, DateTime from, DateTime to);
    Task<List<StudentLiveSessionDto>> ListMyUpcomingAsync(string userId, int limit);
    Task<(bool Success, string? Error, StudentLiveSessionDto? Session)> RegisterAsync(string userId, string id);
    Task<(bool Success, string? Error, StudentLiveSessionDto? Session)> UnregisterAsync(string userId, string id);
}

public class LiveSessionService : ILiveSessionService
{
    private const int MaxSlotsPerRequest = 100;
    private const int MaxCapacity = 1000;
    private static readonly TimeSpan MaxDuration = TimeSpan.FromHours(8);
    private static readonly TimeSpan MaxRange = TimeSpan.FromDays(370);

    private readonly IMongoDbContext _context;

    public LiveSessionService(IMongoDbContext context)
    {
        _context = context;
    }

    // ───────────────────────────── Admin ─────────────────────────────

    public async Task<List<AdminLiveSessionDto>> ListAdminAsync(DateTime from, DateTime to, string? courseId)
    {
        var (start, end) = NormalizeRange(from, to);
        var filter = Builders<LiveSession>.Filter.Gte(s => s.StartAt, start)
                   & Builders<LiveSession>.Filter.Lt(s => s.StartAt, end);

        if (!string.IsNullOrWhiteSpace(courseId))
            filter &= Builders<LiveSession>.Filter.Eq(s => s.CourseId, courseId.Trim());

        var sessions = await _context.LiveSessions.Find(filter).SortBy(s => s.StartAt).ToListAsync();
        return sessions.Select(MapToAdminDto).ToList();
    }

    public async Task<(bool Success, string? Error, List<AdminLiveSessionDto>? Sessions)> CreateAsync(
        CreateLiveSessionsRequest request)
    {
        var commonError = ValidateCommon(request.Title, request.MeetingUrl, request.Capacity);
        if (commonError is not null)
            return (false, commonError, null);

        if (request.Slots is null || request.Slots.Count == 0)
            return (false, "Cần ít nhất một khung giờ học.", null);

        if (request.Slots.Count > MaxSlotsPerRequest)
            return (false, $"Mỗi lần tạo tối đa {MaxSlotsPerRequest} buổi học.", null);

        var course = await _context.Courses
            .Find(c => c.CourseId == (request.CourseId ?? string.Empty).Trim())
            .FirstOrDefaultAsync();
        if (course is null)
            return (false, "Khóa học không tồn tại.", null);

        foreach (var slot in request.Slots)
        {
            var slotError = ValidateSlot(ToUtc(slot.StartAt), ToUtc(slot.EndAt), requireFuture: true);
            if (slotError is not null)
                return (false, slotError, null);
        }

        var seriesId = request.Slots.Count > 1 ? ObjectId.GenerateNewId().ToString() : null;
        var now = DateTime.UtcNow;

        var sessions = request.Slots
            .OrderBy(s => s.StartAt)
            .Select(slot => new LiveSession
            {
                CourseId = course.CourseId,
                CourseTitle = course.Title,
                Title = request.Title.Trim(),
                Description = request.Description?.Trim() ?? string.Empty,
                Teacher = string.IsNullOrWhiteSpace(request.Teacher) ? course.Lecturer : request.Teacher.Trim(),
                StartAt = ToUtc(slot.StartAt),
                EndAt = ToUtc(slot.EndAt),
                MeetingUrl = request.MeetingUrl.Trim(),
                Capacity = request.Capacity,
                SeriesId = seriesId,
                CreatedAt = now,
                UpdatedAt = now
            })
            .ToList();

        await _context.LiveSessions.InsertManyAsync(sessions);
        return (true, null, sessions.Select(MapToAdminDto).ToList());
    }

    public async Task<(bool Success, string? Error, AdminLiveSessionDto? Session)> UpdateAsync(
        string id, UpdateLiveSessionRequest request)
    {
        if (!ObjectId.TryParse(id, out _))
            return (false, "Buổi học không tồn tại.", null);

        var session = await _context.LiveSessions.Find(s => s.Id == id).FirstOrDefaultAsync();
        if (session is null)
            return (false, "Buổi học không tồn tại.", null);

        var commonError = ValidateCommon(request.Title, request.MeetingUrl, request.Capacity);
        if (commonError is not null)
            return (false, commonError, null);

        var startAt = ToUtc(request.StartAt);
        var endAt = ToUtc(request.EndAt);
        // Chỉ bắt buộc ở tương lai khi Admin đổi giờ — sửa thông tin buổi đã qua vẫn được.
        var timeChanged = startAt != session.StartAt || endAt != session.EndAt;
        var slotError = ValidateSlot(startAt, endAt, requireFuture: timeChanged);
        if (slotError is not null)
            return (false, slotError, null);

        // Lọc theo RegisteredCount hiện tại để không giảm số chỗ dưới số người đã đăng ký khi có đăng ký đồng thời.
        var filter = Builders<LiveSession>.Filter.Eq(s => s.Id, id)
                   & Builders<LiveSession>.Filter.Lte(s => s.RegisteredCount, request.Capacity);

        var update = Builders<LiveSession>.Update
            .Set(s => s.Title, request.Title.Trim())
            .Set(s => s.Description, request.Description?.Trim() ?? string.Empty)
            .Set(s => s.Teacher, request.Teacher?.Trim() ?? string.Empty)
            .Set(s => s.MeetingUrl, request.MeetingUrl.Trim())
            .Set(s => s.Capacity, request.Capacity)
            .Set(s => s.StartAt, startAt)
            .Set(s => s.EndAt, endAt)
            .Set(s => s.UpdatedAt, DateTime.UtcNow);

        var updated = await _context.LiveSessions.FindOneAndUpdateAsync(
            filter, update, new FindOneAndUpdateOptions<LiveSession> { ReturnDocument = ReturnDocument.After });

        if (updated is null)
            return (false, "Số chỗ không được nhỏ hơn số học viên đã đăng ký.", null);

        return (true, null, MapToAdminDto(updated));
    }

    public async Task<(bool Success, string? Error)> SetCancelledAsync(string id, bool cancelled)
    {
        if (!ObjectId.TryParse(id, out _))
            return (false, "Buổi học không tồn tại.");

        var result = await _context.LiveSessions.UpdateOneAsync(
            s => s.Id == id,
            Builders<LiveSession>.Update
                .Set(s => s.IsCancelled, cancelled)
                .Set(s => s.UpdatedAt, DateTime.UtcNow));

        return result.MatchedCount == 0 ? (false, "Buổi học không tồn tại.") : (true, null);
    }

    public async Task<(bool Success, string? Error, long DeletedCount)> DeleteAsync(string id, bool wholeSeries)
    {
        if (!ObjectId.TryParse(id, out _))
            return (false, "Buổi học không tồn tại.", 0);

        var session = await _context.LiveSessions.Find(s => s.Id == id).FirstOrDefaultAsync();
        if (session is null)
            return (false, "Buổi học không tồn tại.", 0);

        if (wholeSeries && !string.IsNullOrEmpty(session.SeriesId))
        {
            // Xóa buổi này và các buổi sau trong cùng chuỗi — giữ nguyên các buổi đã diễn ra trước đó.
            var result = await _context.LiveSessions.DeleteManyAsync(
                s => s.SeriesId == session.SeriesId && s.StartAt >= session.StartAt);
            return (true, null, result.DeletedCount);
        }

        var single = await _context.LiveSessions.DeleteOneAsync(s => s.Id == id);
        return (true, null, single.DeletedCount);
    }

    public async Task<List<LiveSessionAttendeeDto>?> GetAttendeesAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
            return null;

        var session = await _context.LiveSessions.Find(s => s.Id == id).FirstOrDefaultAsync();
        return session?.Attendees
            .OrderBy(a => a.RegisteredAt)
            .Select(a => new LiveSessionAttendeeDto(a.UserId, a.FullName, a.RegisteredAt))
            .ToList();
    }

    // ─────────────────────────── Học viên ───────────────────────────

    public async Task<List<StudentLiveSessionDto>> ListForStudentAsync(string userId, DateTime from, DateTime to)
    {
        var enrolled = await GetEnrolledCourseIdsAsync(userId);
        if (enrolled.Count == 0)
            return [];

        var (start, end) = NormalizeRange(from, to);
        var sessions = await _context.LiveSessions
            .Find(s => enrolled.Contains(s.CourseId) && s.StartAt >= start && s.StartAt < end)
            .SortBy(s => s.StartAt)
            .ToListAsync();

        return sessions.Select(s => MapToStudentDto(s, userId)).ToList();
    }

    public async Task<List<StudentLiveSessionDto>> ListMyUpcomingAsync(string userId, int limit)
    {
        var now = DateTime.UtcNow;
        var filter = Builders<LiveSession>.Filter.ElemMatch(s => s.Attendees, a => a.UserId == userId)
                   & Builders<LiveSession>.Filter.Gt(s => s.EndAt, now);

        var sessions = await _context.LiveSessions
            .Find(filter)
            .SortBy(s => s.StartAt)
            .Limit(Math.Clamp(limit, 1, 20))
            .ToListAsync();

        return sessions.Select(s => MapToStudentDto(s, userId)).ToList();
    }

    public async Task<(bool Success, string? Error, StudentLiveSessionDto? Session)> RegisterAsync(
        string userId, string id)
    {
        if (!ObjectId.TryParse(id, out _))
            return (false, "Buổi học không tồn tại.", null);

        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        if (user is null || user.Role != Roles.Student)
            return (false, "Chỉ học viên mới có thể đăng ký buổi học.", null);

        var session = await _context.LiveSessions.Find(s => s.Id == id).FirstOrDefaultAsync();
        if (session is null)
            return (false, "Buổi học không tồn tại.", null);

        if (!user.EnrolledCourseIds.Contains(session.CourseId))
            return (false, "Bạn cần được duyệt vào khóa học trước khi đăng ký buổi live.", null);

        if (session.IsCancelled)
            return (false, "Buổi học này đã bị hủy.", null);

        if (session.StartAt <= DateTime.UtcNow)
            return (false, "Buổi học đã bắt đầu hoặc đã kết thúc, không thể đăng ký.", null);

        if (session.Attendees.Any(a => a.UserId == userId))
            return (false, "Bạn đã đăng ký buổi học này.", MapToStudentDto(session, userId));

        // ── Cập nhật có điều kiện: chưa đầy chỗ + chưa đăng ký → tránh vượt số chỗ khi nhiều người bấm cùng lúc ──
        var filter = Builders<LiveSession>.Filter.Eq(s => s.Id, id)
                   & Builders<LiveSession>.Filter.Eq(s => s.IsCancelled, false)
                   & Builders<LiveSession>.Filter.Gt(s => s.StartAt, DateTime.UtcNow)
                   & Builders<LiveSession>.Filter.Lt(s => s.RegisteredCount, session.Capacity)
                   & Builders<LiveSession>.Filter.Eq(s => s.Capacity, session.Capacity)
                   & Builders<LiveSession>.Filter.Not(
                       Builders<LiveSession>.Filter.ElemMatch(s => s.Attendees, a => a.UserId == userId));

        var update = Builders<LiveSession>.Update
            .Push(s => s.Attendees, new LiveSessionAttendee
            {
                UserId = userId,
                FullName = user.FullName,
                RegisteredAt = DateTime.UtcNow
            })
            .Inc(s => s.RegisteredCount, 1);

        var updated = await _context.LiveSessions.FindOneAndUpdateAsync(
            filter, update, new FindOneAndUpdateOptions<LiveSession> { ReturnDocument = ReturnDocument.After });

        if (updated is null)
        {
            // Đọc lại để báo đúng lý do (đã đầy / vừa đăng ký ở tab khác / Admin vừa đổi số chỗ)
            var latest = await _context.LiveSessions.Find(s => s.Id == id).FirstOrDefaultAsync();
            if (latest is not null && latest.Attendees.Any(a => a.UserId == userId))
                return (false, "Bạn đã đăng ký buổi học này.", MapToStudentDto(latest, userId));

            return (false, "Buổi học đã đủ chỗ.", latest is null ? null : MapToStudentDto(latest, userId));
        }

        return (true, null, MapToStudentDto(updated, userId));
    }

    public async Task<(bool Success, string? Error, StudentLiveSessionDto? Session)> UnregisterAsync(
        string userId, string id)
    {
        if (!ObjectId.TryParse(id, out _))
            return (false, "Buổi học không tồn tại.", null);

        var filter = Builders<LiveSession>.Filter.Eq(s => s.Id, id)
                   & Builders<LiveSession>.Filter.Gt(s => s.StartAt, DateTime.UtcNow)
                   & Builders<LiveSession>.Filter.ElemMatch(s => s.Attendees, a => a.UserId == userId);

        var update = Builders<LiveSession>.Update
            .PullFilter(s => s.Attendees, a => a.UserId == userId)
            .Inc(s => s.RegisteredCount, -1);

        var updated = await _context.LiveSessions.FindOneAndUpdateAsync(
            filter, update, new FindOneAndUpdateOptions<LiveSession> { ReturnDocument = ReturnDocument.After });

        if (updated is null)
        {
            var latest = await _context.LiveSessions.Find(s => s.Id == id).FirstOrDefaultAsync();
            if (latest is null)
                return (false, "Buổi học không tồn tại.", null);

            if (!latest.Attendees.Any(a => a.UserId == userId))
                return (false, "Bạn chưa đăng ký buổi học này.", MapToStudentDto(latest, userId));

            return (false, "Buổi học đã bắt đầu, không thể hủy đăng ký.", MapToStudentDto(latest, userId));
        }

        return (true, null, MapToStudentDto(updated, userId));
    }

    // ─────────────────────────── Helpers ───────────────────────────

    private async Task<List<string>> GetEnrolledCourseIdsAsync(string userId)
    {
        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        return user?.EnrolledCourseIds ?? [];
    }

    private static string? ValidateCommon(string? title, string? meetingUrl, int capacity)
    {
        if (string.IsNullOrWhiteSpace(title))
            return "Tiêu đề buổi học không được để trống.";

        if (title.Trim().Length > 200)
            return "Tiêu đề buổi học tối đa 200 ký tự.";

        if (string.IsNullOrWhiteSpace(meetingUrl)
            || !Uri.TryCreate(meetingUrl.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return "Link phòng học phải là đường dẫn http(s) hợp lệ.";

        if (capacity < 1 || capacity > MaxCapacity)
            return $"Số chỗ phải từ 1 đến {MaxCapacity}.";

        return null;
    }

    private static string? ValidateSlot(DateTime startAt, DateTime endAt, bool requireFuture)
    {
        if (endAt <= startAt)
            return "Giờ kết thúc phải sau giờ bắt đầu.";

        if (endAt - startAt > MaxDuration)
            return "Một buổi học tối đa 8 tiếng.";

        if (requireFuture && startAt <= DateTime.UtcNow)
            return "Không thể xếp lịch vào thời điểm đã qua.";

        return null;
    }

    private static (DateTime Start, DateTime End) NormalizeRange(DateTime from, DateTime to)
    {
        var start = ToUtc(from);
        var end = ToUtc(to);
        if (end <= start)
            end = start.AddDays(7);
        if (end - start > MaxRange)
            end = start + MaxRange;
        return (start, end);
    }

    /// <summary>Chuẩn hóa về UTC — FE gửi ISO có "Z", nhưng phòng trường hợp gửi giờ không kèm múi.</summary>
    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static AdminLiveSessionDto MapToAdminDto(LiveSession s) => new(
        s.Id, s.CourseId, s.CourseTitle, s.Title, s.Description, s.Teacher,
        s.StartAt, s.EndAt, s.MeetingUrl, s.Capacity, s.RegisteredCount, s.IsCancelled, s.SeriesId);

    private static StudentLiveSessionDto MapToStudentDto(LiveSession s, string userId)
    {
        var isRegistered = s.Attendees.Any(a => a.UserId == userId);
        return new StudentLiveSessionDto(
            s.Id, s.CourseId, s.CourseTitle, s.Title, s.Description, s.Teacher,
            s.StartAt, s.EndAt, s.Capacity, s.RegisteredCount, s.IsCancelled, isRegistered,
            isRegistered && !s.IsCancelled ? s.MeetingUrl : null);
    }
}
