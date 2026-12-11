using GoJapanBE.Constants;
using GoJapanBE.DTOs;
using GoJapanBE.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IUserService
{
    Task<(bool Success, string? Error, RegisterResponse? Response)> RegisterAsync(RegisterRequest request);
    Task<(bool Success, string? Error)> VerifyOtpAsync(VerifyOtpRequest request);
    Task<(bool Success, string? Error, AuthResponse? Response)> LoginAsync(LoginRequest request);
    Task<User?> GetByIdAsync(string userId);
    Task<(bool Success, string? Error)> EnrollCourseAsync(string userId, string courseId);
    Task<List<CourseResponse>> GetEnrolledCoursesAsync(string userId);
    Task RecordLoginAsync(string userId);
    Task SetOnlineStatusAsync(string userId, bool isOnline);
    Task ResetAllOnlineStatusAsync();
    Task UpdateCurrentCourseIdAsync(string userId, string courseId);
    Task<UserProfileDto?> GetProfileAsync(string userId);
    Task<(bool Success, string? Error, UserProfileDto? Profile)> UpdateMyProfileAsync(string userId, UpdateMyProfileRequest request);
    Task<(bool Success, string? Error)> ChangePasswordAsync(string userId, string currentPassword, string newPassword);
}

public class UserService : IUserService
{
    private readonly IMongoDbContext _context;
    private readonly IOtpService _otpService;

    // Thời gian OTP có hiệu lực (5 phút theo yêu cầu)
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(5);

    public UserService(IMongoDbContext context, IOtpService otpService)
    {
        _context = context;
        _otpService = otpService;
    }

    public async Task<(bool Success, string? Error, RegisterResponse? Response)> RegisterAsync(RegisterRequest request)
    {
        // ── Bước 1: Validate dữ liệu đầu vào ──
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            return (false, "Username và mật khẩu không được để trống.", null);

        if (string.IsNullOrWhiteSpace(request.FullName))
            return (false, "Họ và tên không được để trống.", null);

        if (request.DateOfBirth == default)
            return (false, "Ngày sinh không hợp lệ.", null);

        // Kiểm tra phương thức xác thực OTP hợp lệ
        if (request.VerificationMethod != VerificationMethods.Email &&
            request.VerificationMethod != VerificationMethods.Phone)
            return (false, "Phương thức xác thực không hợp lệ.", null);

        if (request.VerificationMethod == VerificationMethods.Email &&
            string.IsNullOrWhiteSpace(request.Email))
            return (false, "Email bắt buộc khi chọn xác thực qua Email.", null);

        if (request.VerificationMethod == VerificationMethods.Phone &&
            string.IsNullOrWhiteSpace(request.PhoneNumber))
            return (false, "Số điện thoại bắt buộc khi chọn xác thực qua SMS.", null);

        // ── Bước 2: Kiểm tra trùng username ──
        var existing = await _context.Users
            .Find(u => u.Username == request.Username)
            .FirstOrDefaultAsync();

        if (existing is not null)
            return (false, "Username đã tồn tại.", null);

        // ── Bước 3: Sinh OTP và tính thời gian hết hạn ──
        // TEMP: Tạm bỏ qua OTP — bật lại khi cần xác thực
        // DateTime.UtcNow: luôn dùng UTC khi lưu DB để tránh lệch múi giờ
        // var otp = _otpService.GenerateOtp();
        // var expiryTime = DateTime.UtcNow.Add(OtpLifetime);

        // ── Bước 4: Tạo document User và insert vào MongoDB ──
        var user = new User
        {
            Username = request.Username.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            FullName = request.FullName.Trim(),
            DateOfBirth = request.DateOfBirth.ToUniversalTime(),
            Gender = request.Gender.Trim(),
            Email = request.Email?.Trim() ?? string.Empty,
            PhoneNumber = request.PhoneNumber?.Trim() ?? string.Empty,
            // TEMP: Tạm bỏ qua OTP — đăng ký xong được login ngay
            IsVerified = true,
            // IsVerified = false,           // Chưa xác thực → chưa được login
            // VerificationOtp = otp,        // Lưu OTP tạm vào DB (cache OTP)
            // OtpExpiryTime = expiryTime,   // BSON Date lưu dạng ISODate trong MongoDB
            Role = Roles.Student,
            LoginCount = 0,
            IsOnline = false,
            CreatedAt = DateTime.UtcNow
        };

        await _context.Users.InsertOneAsync(user);

        // ── Bước 5: Gửi OTP qua kênh đã chọn (bất đồng bộ, không chặn response) ──
        // TEMP: Tạm bỏ qua OTP — bật lại khi cần xác thực
        // if (request.VerificationMethod == VerificationMethods.Email)
        //     await _otpService.SendEmailOtpAsync(user.Email, otp);
        // else
        //     await _otpService.SendSmsOtpAsync(user.PhoneNumber, otp);

        var response = new RegisterResponse(
            // TEMP: Tạm bỏ qua OTP — bật lại message cũ khi cần xác thực
            "Đăng ký thành công. Bạn có thể đăng nhập ngay.",
            RequiresOtpVerification: false,
            // "Đăng ký thành công. Vui lòng nhập mã OTP để kích hoạt tài khoản.",
            // RequiresOtpVerification: true,
            Username: user.Username);

        return (true, null, response);
    }

    public async Task<(bool Success, string? Error)> VerifyOtpAsync(VerifyOtpRequest request)
    {
        // ── Bước 1: Tìm user theo username trong collection "users" ──
        var user = await _context.Users
            .Find(u => u.Username == request.Username)
            .FirstOrDefaultAsync();

        if (user is null)
            return (false, "Không tìm thấy tài khoản.");

        // Đã verify rồi thì không cần verify lại
        if (user.IsVerified)
            return (false, "Tài khoản đã được xác thực trước đó.");

        // ── Bước 2: Kiểm tra OTP còn tồn tại trong DB không ──
        if (string.IsNullOrEmpty(user.VerificationOtp))
            return (false, "Không có mã OTP hợp lệ. Vui lòng đăng ký lại.");

        // ── Bước 3: Kiểm tra thời gian hết hạn ──
        // So sánh DateTime UTC: nếu UtcNow > OtpExpiryTime → OTP đã hết hạn
        if (user.OtpExpiryTime is null || DateTime.UtcNow > user.OtpExpiryTime.Value)
            return (false, "Mã OTP đã hết hạn. Vui lòng đăng ký lại để nhận mã mới.");

        // ── Bước 4: Đối chiếu mã OTP (so sánh chuỗi, không phân biệt khoảng trắng) ──
        if (user.VerificationOtp != request.OtpCode.Trim())
            return (false, "Mã OTP không đúng.");

        // ── Bước 5: Cập nhật trạng thái verified và XÓA OTP khỏi DB ──
        // Xóa OTP ngay sau khi dùng để tránh tái sử dụng (one-time password)
        var filter = Builders<User>.Filter.Eq(u => u.Id, user.Id);
        var update = Builders<User>.Update
            .Set(u => u.IsVerified, true)
            .Set(u => u.VerificationOtp, string.Empty)  // Xóa OTP
            .Unset(u => u.OtpExpiryTime);               // Xóa field hết hạn

        await _context.Users.UpdateOneAsync(filter, update);

        return (true, null);
    }

    public async Task<(bool Success, string? Error, AuthResponse? Response)> LoginAsync(LoginRequest request)
    {
        var user = await _context.Users
            .Find(u => u.Username == request.Username)
            .FirstOrDefaultAsync();

        // Tài khoản đã xóa mềm → coi như không tồn tại (không lộ thông tin tài khoản)
        if (user is null || user.DeletedAt is not null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return (false, "Username hoặc mật khẩu không đúng.", null);

        // Chặn đăng nhập nếu Admin đã khóa tài khoản
        if (user.IsLocked)
            return (false, "Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.", null);

        // Chặn login nếu chưa xác thực OTP
        // User cũ trong DB (không có field IsVerified) sẽ mặc định false → cần verify
        // Admin được seed với IsVerified = true
        // TEMP: Tạm bỏ qua OTP — bật lại khi cần xác thực
        // if (!user.IsVerified)
        //     return (false, "Tài khoản chưa được xác thực OTP. Vui lòng hoàn tất xác thực trước khi đăng nhập.", null);

        await RecordLoginAsync(user.Id);

        return (true, null, new AuthResponse(string.Empty, user.Id, user.Username, user.Role));
    }

    public async Task RecordLoginAsync(string userId)
    {
        var filter = Builders<User>.Filter.Eq(u => u.Id, userId);
        var update = Builders<User>.Update
            .Inc(u => u.LoginCount, 1)
            .Set(u => u.LastLoginAt, DateTime.UtcNow);
        // IsOnline KHÔNG gán ở đây — chỉ bật khi user thực sự kết nối SignalR (ChatHub)

        await _context.Users.UpdateOneAsync(filter, update);
    }

    public async Task SetOnlineStatusAsync(string userId, bool isOnline)
    {
        var filter = Builders<User>.Filter.Eq(u => u.Id, userId);
        var update = Builders<User>.Update.Set(u => u.IsOnline, isOnline);
        await _context.Users.UpdateOneAsync(filter, update);
    }

    /// <summary>
    /// Đưa toàn bộ user về Offline — gọi khi server khởi động,
    /// vì lúc đó chưa có kết nối SignalR nào (dọn trạng thái kẹt do server tắt đột ngột).
    /// </summary>
    public async Task ResetAllOnlineStatusAsync()
    {
        var filter = Builders<User>.Filter.Eq(u => u.IsOnline, true);
        var update = Builders<User>.Update.Set(u => u.IsOnline, false);
        await _context.Users.UpdateManyAsync(filter, update);
    }

    public async Task UpdateCurrentCourseIdAsync(string userId, string courseId)
    {
        var filter = Builders<User>.Filter.Eq(u => u.Id, userId);
        var update = Builders<User>.Update.Set(u => u.CurrentCourseId, courseId);
        await _context.Users.UpdateOneAsync(filter, update);
    }

    public async Task<UserProfileDto?> GetProfileAsync(string userId)
    {
        var user = await GetByIdAsync(userId);
        if (user is null) return null;

        string? courseTitle = null;
        if (!string.IsNullOrEmpty(user.CurrentCourseId))
        {
            // CurrentCourseId lưu mã CourseId do Admin nhập
            var course = await _context.Courses
                .Find(c => c.CourseId == user.CurrentCourseId)
                .FirstOrDefaultAsync();
            courseTitle = course?.Title;
        }

        return new UserProfileDto(
            user.Id,
            user.Username,
            user.FullName,
            user.DateOfBirth,
            user.Gender,
            user.LoginCount,
            user.LastLoginAt,
            user.IsOnline,
            user.CurrentCourseId,
            courseTitle,
            user.AvatarUrl,
            user.Email ?? string.Empty,
            user.PhoneNumber ?? string.Empty);
    }

    /// <summary>
    /// Người dùng tự cập nhật hồ sơ: chỉ họ tên, ngày sinh, giới tính (không ghi đè toàn bộ document).
    /// </summary>
    public async Task<(bool Success, string? Error, UserProfileDto? Profile)> UpdateMyProfileAsync(
        string userId,
        UpdateMyProfileRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            return (false, "Họ và tên không được để trống.", null);

        if (request.FullName.Trim().Length > 100)
            return (false, "Họ và tên tối đa 100 ký tự.", null);

        if (request.DateOfBirth == default || request.DateOfBirth > DateTime.UtcNow)
            return (false, "Ngày sinh không hợp lệ.", null);

        if (string.IsNullOrWhiteSpace(request.Gender))
            return (false, "Giới tính không được để trống.", null);

        var filter = Builders<User>.Filter.Eq(u => u.Id, userId);
        var update = Builders<User>.Update
            .Set(u => u.FullName, request.FullName.Trim())
            .Set(u => u.DateOfBirth, request.DateOfBirth.ToUniversalTime())
            .Set(u => u.Gender, request.Gender.Trim());

        var result = await _context.Users.UpdateOneAsync(filter, update);
        if (result.MatchedCount == 0)
            return (false, "Không tìm thấy người dùng.", null);

        return (true, null, await GetProfileAsync(userId));
    }

    /// <summary>
    /// Đổi mật khẩu cho user đang đăng nhập: kiểm tra mật khẩu hiện tại rồi lưu hash mật khẩu mới.
    /// </summary>
    public async Task<(bool Success, string? Error)> ChangePasswordAsync(string userId, string currentPassword, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
            return (false, "Mật khẩu mới phải có tối thiểu 6 ký tự.");

        var user = await GetByIdAsync(userId);
        if (user is null)
            return (false, "Không tìm thấy người dùng.");

        if (!BCrypt.Net.BCrypt.Verify(currentPassword, user.PasswordHash))
            return (false, "Mật khẩu hiện tại không đúng.");

        if (currentPassword == newPassword)
            return (false, "Mật khẩu mới phải khác mật khẩu hiện tại.");

        var filter = Builders<User>.Filter.Eq(u => u.Id, userId);
        var update = Builders<User>.Update.Set(u => u.PasswordHash, BCrypt.Net.BCrypt.HashPassword(newPassword));
        await _context.Users.UpdateOneAsync(filter, update);

        return (true, null);
    }

    public async Task<User?> GetByIdAsync(string userId)
    {
        return await _context.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
    }

    public async Task<(bool Success, string? Error)> EnrollCourseAsync(string userId, string courseId)
    {
        // courseId ở đây là mã CourseId do Admin nhập, không phải MongoDB _id
        var course = await _context.Courses
            .Find(c => c.CourseId == courseId)
            .FirstOrDefaultAsync();

        if (course is null)
            return (false, "Khóa học không tồn tại.");

        if (course.IsHidden)
            return (false, "Khóa học này hiện không mở đăng ký.");

        // ── $addToSet: đẩy mã CourseId vào mảng EnrolledCourseIds (không trùng lặp) ──
        var filter = Builders<User>.Filter.Eq(u => u.Id, userId);
        var update = Builders<User>.Update.AddToSet(u => u.EnrolledCourseIds, course.CourseId);
        var result = await _context.Users.UpdateOneAsync(filter, update);

        return result.IsAcknowledged
            ? (true, null)
            : (false, "Không thể đăng ký khóa học.");
    }

    public async Task<List<CourseResponse>> GetEnrolledCoursesAsync(string userId)
    {
        // ── Aggregation: $lookup khóa học theo mảng EnrolledCourseIds (lưu mã CourseId) ──
        // So khớp trường CourseId trong collection courses với phần tử trong mảng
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
                                "$CourseId",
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
            new BsonDocument("$replaceRoot", new BsonDocument("newRoot", "$enrolledCourses")),
            // Danh sách khóa đã đăng ký chỉ cần thông tin tóm tắt — bỏ nội dung HTML và từ vựng bài học
            new BsonDocument("$project", new BsonDocument(
                CourseService.SummaryExcludedLessonFields.Select(f => new BsonElement(f, 0))))
        };

        var courses = await _context.Users
            .Aggregate<Course>(pipeline)
            .ToListAsync();

        return courses.Select(CourseService.MapToSummaryResponse).ToList();
    }
}
