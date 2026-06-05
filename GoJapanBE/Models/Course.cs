using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

public class Course
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Lecturer { get; set; } = string.Empty;

    public string Duration { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public List<Lesson> Lessons { get; set; } = [];
}
