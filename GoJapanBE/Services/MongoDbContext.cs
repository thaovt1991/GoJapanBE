using GoJapanBE.Configuration;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IMongoDbContext
{
    IMongoCollection<User> Users { get; }
    IMongoCollection<Course> Courses { get; }
    IMongoCollection<ChatMessage> ChatMessages { get; }
    IMongoCollection<CourseFile> CourseFiles { get; }
}

public class MongoDbContext : IMongoDbContext
{
    public MongoDbContext(MongoDbSettings settings)
    {
        var client = new MongoClient(settings.ConnectionString);
        var database = client.GetDatabase(settings.DatabaseName);
        Users = database.GetCollection<User>("users");
        Courses = database.GetCollection<Course>("courses");
        ChatMessages = database.GetCollection<ChatMessage>("ChatMessages");
        CourseFiles = database.GetCollection<CourseFile>("courseFiles");

        // ── Unique index trên CourseId — đảm bảo mã khóa học Admin nhập không trùng ──
        var courseIdIndex = new CreateIndexModel<Course>(
            Builders<Course>.IndexKeys.Ascending(c => c.CourseId),
            new CreateIndexOptions { Unique = true, Sparse = true });

        Courses.Indexes.CreateOne(courseIdIndex);
    }

    public IMongoCollection<User> Users { get; }
    public IMongoCollection<Course> Courses { get; }
    public IMongoCollection<ChatMessage> ChatMessages { get; }
    public IMongoCollection<CourseFile> CourseFiles { get; }
}
