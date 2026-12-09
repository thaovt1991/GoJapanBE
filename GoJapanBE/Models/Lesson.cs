namespace GoJapanBE.Models;

public class Lesson
{
    public string LessonId { get; set; } = Guid.NewGuid().ToString();

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public int Order { get; set; }

    /// <summary>Từ vựng của bài học (bài cũ không có trường này → danh sách rỗng)</summary>
    public List<LessonVocabulary> Vocabularies { get; set; } = [];
}

public class LessonVocabulary
{
    /// <summary>Từ (kanji / kana)</summary>
    public string Word { get; set; } = string.Empty;

    /// <summary>Cách đọc (hiragana / katakana / romaji)</summary>
    public string Reading { get; set; } = string.Empty;

    /// <summary>Nghĩa tiếng Việt</summary>
    public string Meaning { get; set; } = string.Empty;
}
