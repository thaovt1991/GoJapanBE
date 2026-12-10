namespace GoJapanBE.Models;

public class Lesson
{
    public string LessonId { get; set; } = Guid.NewGuid().ToString();

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    /// <summary>Thứ tự trong cùng một bài cha</summary>
    public int Order { get; set; }

    /// <summary>Bài cha (null = bài cấp 1). Tối đa 4 cấp — xem LessonTree.</summary>
    public string? ParentLessonId { get; set; }

    /// <summary>Kiểu chữ / màu của tiêu đề (null = mặc định)</summary>
    public LessonTitleStyle? TitleStyle { get; set; }

    /// <summary>Từ vựng của bài học (bài cũ không có trường này → danh sách rỗng)</summary>
    public List<LessonVocabulary> Vocabularies { get; set; } = [];
}

public class LessonTitleStyle
{
    public bool Bold { get; set; }

    public bool Italic { get; set; }

    public bool Underline { get; set; }

    /// <summary>Mã màu hex trong bảng màu cho phép (LessonMapping.TitleColors), null = màu mặc định</summary>
    public string? Color { get; set; }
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
