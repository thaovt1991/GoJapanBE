using GoJapanBE.Constants;
using GoJapanBE.Models;
using GoJapanBE.Services;
using MongoDB.Driver;

namespace GoJapanBE.Seed;

public static class DataSeeder
{
    public static async Task SeedAdminAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IMongoDbContext>();
        // ── Lấy dịch vụ IConfiguration để đọc file appsettings.json ──
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        // Đọc thông tin Admin từ file config, nếu file config trống thì lấy giá trị mặc định tránh lỗi sập app
        var adminUsername = configuration["Administrator:Username"] ?? "admin";
        var adminPassword = configuration["Administrator:Password"] ?? "Admin@123";

        var adminExists = await context.Users
            .Find(u => u.Role == Roles.Admin)
            .AnyAsync();

        if (adminExists)
            return;

        var admin = new User
        {
            Username = "admin",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
            FullName = "Quản trị viên",
            DateOfBirth = new DateTime(1990, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            Gender = "Khác",
            Role = Roles.Admin,
            IsVerified = true,  // Admin không cần OTP
            LoginCount = 0,
            IsOnline = false,
            CreatedAt = DateTime.UtcNow
        };

        await context.Users.InsertOneAsync(admin);
    }
}
