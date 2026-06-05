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
            Role = Roles.Admin,
            CreatedAt = DateTime.UtcNow
        };

        await context.Users.InsertOneAsync(admin);
    }
}
