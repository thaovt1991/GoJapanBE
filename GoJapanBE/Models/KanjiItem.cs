using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GoJapanBE.Models;

/// <summary>Một chữ Kanji của khóa học (tab "Luyện Kanji" của trang học).</summary>
public class KanjiItem
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Mã khóa học nghiệp vụ (Course.CourseId), không phải Mongo _id.</summary>
    public string CourseId { get; set; } = string.Empty;

    /// <summary>Chữ Kanji, vd: 日</summary>
    public string Character { get; set; } = string.Empty;

    /// <summary>Âm On (katakana), vd: ニチ、ジツ</summary>
    public string OnReading { get; set; } = string.Empty;

    /// <summary>Âm Kun (hiragana), vd: ひ、か</summary>
    public string KunReading { get; set; } = string.Empty;

    /// <summary>Âm Hán Việt, vd: NHẬT</summary>
    public string HanViet { get; set; } = string.Empty;

    /// <summary>Nghĩa tiếng Việt</summary>
    public string Meaning { get; set; } = string.Empty;

    /// <summary>Số nét (0 = không ghi)</summary>
    public int StrokeCount { get; set; }

    /// <summary>Nhóm hiển thị, vd: "Bài 1" (rỗng = chưa phân nhóm)</summary>
    public string Group { get; set; } = string.Empty;

    public int Order { get; set; }

    public List<KanjiExample> Examples { get; set; } = [];

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class KanjiExample
{
    /// <summary>Từ ví dụ, vd: 日本</summary>
    public string Word { get; set; } = string.Empty;

    /// <summary>Cách đọc, vd: にほん</summary>
    public string Reading { get; set; } = string.Empty;

    /// <summary>Nghĩa tiếng Việt</summary>
    public string Meaning { get; set; } = string.Empty;
}
