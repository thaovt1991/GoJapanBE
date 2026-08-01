using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

public class QuizAttempt
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string QuizId { get; set; } = string.Empty;

    public string CourseId { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    public DateTime? SubmittedAt { get; set; }

    public int TimeLimitMinutes { get; set; }

    /// <summary>InProgress | Submitted | TimedOut</summary>
    public string Status { get; set; } = Constants.QuizAttemptStatuses.InProgress;

    public List<QuizAnswer> Answers { get; set; } = [];

    public double Score { get; set; }

    public double MaxScore { get; set; }

    public double Percentage { get; set; }

    public bool IsPassed { get; set; }
}

public class QuizAnswer
{
    public string QuestionId { get; set; } = string.Empty;

    public string? SelectedOptionId { get; set; }

    public string? TextAnswer { get; set; }

    public bool IsCorrect { get; set; }

    public double PointsEarned { get; set; }
}
