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
    IMongoCollection<LearningProgress> LearningProgresses { get; }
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
        LearningProgresses = database.GetCollection<LearningProgress>("LearningProgresses");

        // ── Unique index trên CourseId — đảm bảo mã khóa học Admin nhập không trùng ──
        var courseIdIndex = new CreateIndexModel<Course>(
            Builders<Course>.IndexKeys.Ascending(c => c.CourseId),
            new CreateIndexOptions { Unique = true, Sparse = true });

        Courses.Indexes.CreateOne(courseIdIndex);

        // ── Unique compound index: mỗi học viên chỉ có 1 bản ghi tiến độ / khóa học ──
        var progressIndex = new CreateIndexModel<LearningProgress>(
            Builders<LearningProgress>.IndexKeys
                .Ascending(p => p.UserId)
                .Ascending(p => p.CourseId),
            new CreateIndexOptions { Unique = true });

        LearningProgresses.Indexes.CreateOne(progressIndex);
    }

    public IMongoCollection<User> Users { get; }
    public IMongoCollection<Course> Courses { get; }
    public IMongoCollection<ChatMessage> ChatMessages { get; }
    public IMongoCollection<CourseFile> CourseFiles { get; }
    public IMongoCollection<LearningProgress> LearningProgresses { get; }
}
