using GoJapanBE.Configuration;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IMongoDbContext
{
    IMongoCollection<User> Users { get; }
    IMongoCollection<Course> Courses { get; }
}

public class MongoDbContext : IMongoDbContext
{
    public MongoDbContext(MongoDbSettings settings)
    {
        var client = new MongoClient(settings.ConnectionString);
        var database = client.GetDatabase(settings.DatabaseName);
        Users = database.GetCollection<User>("users");
        Courses = database.GetCollection<Course>("courses");
    }

    public IMongoCollection<User> Users { get; }
    public IMongoCollection<Course> Courses { get; }
}
