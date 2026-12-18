namespace GoJapanBE.Constants;

/// <summary>
/// Loại bài có nội dung + câu hỏi (đọc hiểu / ngữ pháp / bài tập Kanji) — cũng là đoạn route: /api/(admin/)courses/{courseId}/{kind}.
/// </summary>
public static class StudyArticleKinds
{
    public const string Reading = "reading";
    public const string Grammar = "grammar";
    /// <summary>Bài tập Kanji do giáo viên soạn (khác route "kanji" = danh sách chữ Kanji).</summary>
    public const string KanjiExercise = "kanji-exercise";

    public static readonly string[] All = [Reading, Grammar, KanjiExercise];

    /// <summary>Ràng buộc route cho tham số {kind}.</summary>
    public const string RouteConstraint = "regex(^(reading|grammar|kanji-exercise)$)";

    public static bool IsValid(string? kind) => kind is Reading or Grammar or KanjiExercise;

    /// <summary>Tên hiển thị trong thông báo, vd "bài đọc hiểu".</summary>
    public static string Label(string kind) => kind switch
    {
        Grammar => "bài ngữ pháp",
        KanjiExercise => "bài tập Kanji",
        _ => "bài đọc hiểu"
    };
}
