using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

public class User
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string Role { get; set; } = Constants.Roles.Student;

    public List<string> EnrolledCourseIds { get; set; } = [];

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
