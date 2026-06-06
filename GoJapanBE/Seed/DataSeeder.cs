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
