using GoJapanBE.Configuration;
using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Hubs;
using GoJapanBE.Models;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IRegistrationService
{
    Task<(bool Success, string? Error, CourseRegistrationDto? Registration)> JoinCourseAsync(
        string userId, string courseId);
    Task<List<StudentRegistrationSummaryDto>> GetMyRegistrationsAsync(string userId);
    Task<PagedRegistrationsResult> GetPendingRegistrationsAsync(int pageNumber, int pageSize);
    Task<(bool Success, string? Error)> ApproveAsync(string registrationId);
    Task<(bool Success, string? Error)> RejectAsync(string registrationId);
}

public class RegistrationService : IRegistrationService
{
    private readonly IMongoDbContext _context;
    private readonly IHubContext<ChatHub> _hubContext;
    private readonly IEmailService _emailService;
    private readonly AppSettings _appSettings;
    private readonly ILogger<RegistrationService> _logger;

    public RegistrationService(
        IMongoDbContext context,
        IHubContext<ChatHub> hubContext,
        IEmailService emailService,
        AppSettings appSettings,
        ILogger<RegistrationService> logger)
    {
        _context = context;
        _hubContext = hubContext;
        _emailService = emailService;
        _appSettings = appSettings;
        _logger = logger;
    }

    public async Task<(bool Success, string? Error, CourseRegistrationDto? Registration)> JoinCourseAsync(
        string userId,
        string courseId)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            return (false, "Mã khóa học không hợp lệ.", null);

        var user = await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        if (user is null || user.Role != Roles.Student)
            return (false, "Chỉ học viên mới có thể đăng ký khóa học.", null);

        var course = await _context.Courses
            .Find(c => c.CourseId == courseId.Trim())
            .FirstOrDefaultAsync();

        if (course is null)
            return (false, "Khóa học không tồn tại.", null);

        if (course.IsHidden)
            return (false, "Khóa học này hiện không mở đăng ký.", null);

        if (user.EnrolledCourseIds.Contains(course.CourseId))
            return (false, "Bạn đã được cấp quyền học khóa này.", null);

        // ── Kiểm tra đơn Pending hoặc Approved đã tồn tại ──
        var existing = await _context.CourseRegistrations
            .Find(r => r.UserId == userId && r.CourseId == course.CourseId)
            .SortByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync();

        if (existing is not null)
        {
            if (existing.Status == RegistrationStatus.Pending)
                return (false, "Bạn đã có đơn đăng ký đang chờ Admin phê duyệt.", MapToDto(existing));

            if (existing.Status == RegistrationStatus.Approved)
                return (false, "Khóa học này đã được phê duyệt.", MapToDto(existing));
        }

        var registration = new CourseRegistration
        {
            UserId = userId,
            UserFullName = user.FullName,
            CourseId = course.CourseId,
            CourseName = course.Title,
            Price = course.EffectivePrice,
            OriginalPrice = course.Price,
            Status = RegistrationStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await _context.CourseRegistrations.InsertOneAsync(registration);

        // ── Bắn thông báo real-time tới nhóm Admin đang trực tuyến ──
        var adminNotification = new AdminNotificationDto(
            "Registration",
            user.FullName,
            TruncateContent($"Đăng ký khóa {course.Title} ({course.CourseId})"),
            DateTime.UtcNow,
            userId,
            registration.Id);

        await _hubContext.Clients.Group(ChatConstants.AdminGroup)
            .SendAsync("ReceiveAdminNotification", adminNotification);

        await TrySendEmailAsync(() => _emailService.SendCoursePaymentPendingAsync(
            user.Email,
            user.FullName,
            course.Title,
            course.CourseId,
            course.EffectivePrice,
            _appSettings.FrontendUrl));

        return (true, null, MapToDto(registration));
    }

    public async Task<List<StudentRegistrationSummaryDto>> GetMyRegistrationsAsync(string userId)
    {
        var registrations = await _context.CourseRegistrations
            .Find(r => r.UserId == userId)
            .SortByDescending(r => r.CreatedAt)
            .ToListAsync();

        // ── Lấy trạng thái mới nhất theo từng CourseId ──
        return registrations
            .GroupBy(r => r.CourseId)
            .Select(g => new StudentRegistrationSummaryDto(g.First().CourseId, g.First().Status))
            .ToList();
    }

    public async Task<PagedRegistrationsResult> GetPendingRegistrationsAsync(
        int pageNumber,
        int pageSize)
    {
        pageNumber = pageNumber < 1 ? 1 : pageNumber;
        pageSize = pageSize < 1 ? 10 : Math.Min(pageSize, 100);

        var filter = Builders<CourseRegistration>.Filter.Eq(r => r.Status, RegistrationStatus.Pending);
        var totalCount = (int)await _context.CourseRegistrations.CountDocumentsAsync(filter);

        var items = await _context.CourseRegistrations
            .Find(filter)
            .SortByDescending(r => r.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync();

        return new PagedRegistrationsResult(
            items.Select(MapToDto).ToList(),
            totalCount,
            pageNumber,
            pageSize);
    }

    public async Task<(bool Success, string? Error)> ApproveAsync(string registrationId)
    {
        var registration = await FindRegistrationAsync(registrationId);
        if (registration is null)
            return (false, "Không tìm thấy đơn đăng ký.");

        if (registration.Status != RegistrationStatus.Pending)
            return (false, "Đơn đăng ký không ở trạng thái chờ duyệt.");

        var now = DateTime.UtcNow;

        // ── Cập nhật trạng thái đơn thành Approved ──
        await _context.CourseRegistrations.UpdateOneAsync(
            Builders<CourseRegistration>.Filter.Eq(r => r.Id, registration.Id),
            Builders<CourseRegistration>.Update
                .Set(r => r.Status, RegistrationStatus.Approved)
                .Set(r => r.ApprovedAt, now));

        // ── $addToSet: đẩy CourseId vào EnrolledCourseIds — mở quyền học ──
        await _context.Users.UpdateOneAsync(
            Builders<User>.Filter.Eq(u => u.Id, registration.UserId),
            Builders<User>.Update.AddToSet(u => u.EnrolledCourseIds, registration.CourseId));

        // ── Thông báo real-time đích danh tới học viên qua UserId ──
        var studentNotification = new StudentNotificationDto(
            "Registration_Update",
            "Quản trị viên",
            $"🎉 Chúc mừng! Khóa học \"{registration.CourseName}\" đã được phê duyệt. Bạn có thể vào học ngay.",
            now,
            true,
            registration.CourseId,
            registration.CourseName);

        await _hubContext.Clients.User(registration.UserId)
            .SendAsync("ReceiveStudentNotification", studentNotification);

        var student = await _context.Users
            .Find(u => u.Id == registration.UserId)
            .FirstOrDefaultAsync();

        if (student is not null)
        {
            await TrySendEmailAsync(() => _emailService.SendCourseApprovedAsync(
                student.Email,
                student.FullName,
                registration.CourseName,
                registration.CourseId,
                _appSettings.FrontendUrl));
        }

        return (true, null);
    }

    public async Task<(bool Success, string? Error)> RejectAsync(string registrationId)
    {
        var registration = await FindRegistrationAsync(registrationId);
        if (registration is null)
            return (false, "Không tìm thấy đơn đăng ký.");

        if (registration.Status != RegistrationStatus.Pending)
            return (false, "Đơn đăng ký không ở trạng thái chờ duyệt.");

        await _context.CourseRegistrations.UpdateOneAsync(
            Builders<CourseRegistration>.Filter.Eq(r => r.Id, registration.Id),
            Builders<CourseRegistration>.Update.Set(r => r.Status, RegistrationStatus.Rejected));

        var studentNotification = new StudentNotificationDto(
            "Registration_Update",
            "Quản trị viên",
            $"Yêu cầu đăng ký khóa \"{registration.CourseName}\" không được chấp thuận. Vui lòng liên hệ Admin để biết thêm chi tiết.",
            DateTime.UtcNow,
            false,
            registration.CourseId,
            registration.CourseName);

        await _hubContext.Clients.User(registration.UserId)
            .SendAsync("ReceiveStudentNotification", studentNotification);

        var student = await _context.Users
            .Find(u => u.Id == registration.UserId)
            .FirstOrDefaultAsync();

        if (student is not null)
        {
            await TrySendEmailAsync(() => _emailService.SendCourseRejectedAsync(
                student.Email,
                student.FullName,
                registration.CourseName,
                registration.CourseId,
                _appSettings.FrontendUrl));
        }

        return (true, null);
    }

    private async Task<CourseRegistration?> FindRegistrationAsync(string registrationId) =>
        await _context.CourseRegistrations
            .Find(r => r.Id == registrationId)
            .FirstOrDefaultAsync();

    private static CourseRegistrationDto MapToDto(CourseRegistration r) =>
        new(r.Id, r.UserId, r.UserFullName, r.CourseId, r.CourseName, r.Price,
            r.Status, r.CreatedAt, r.ApprovedAt, r.OriginalPrice);

    private static string TruncateContent(string content, int maxLength = 120) =>
        content.Length <= maxLength ? content : content[..maxLength] + "…";

    private async Task TrySendEmailAsync(Func<Task> sendAction)
    {
        try
        {
            await sendAction();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Gửi email thông báo khóa học thất bại — bỏ qua, không chặn luồng chính.");
        }
    }
}
