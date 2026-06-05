namespace GoJapanBE.Models;

public class Lesson
{
    public string LessonId { get; set; } = Guid.NewGuid().ToString();

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public int Order { get; set; }
}
