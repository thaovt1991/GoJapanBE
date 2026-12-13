namespace GoJapanBE.Constants;

/// <summary>Loại bài đọc hiểu / ngữ pháp — cũng là đoạn route: /api/(admin/)courses/{courseId}/{kind}.</summary>
public static class StudyArticleKinds
{
    public const string Reading = "reading";
    public const string Grammar = "grammar";

    /// <summary>Ràng buộc route cho tham số {kind}.</summary>
    public const string RouteConstraint = "regex(^(reading|grammar)$)";

    /// <summary>Tên hiển thị trong thông báo, vd "bài đọc hiểu".</summary>
    public static string Label(string kind) => kind == Grammar ? "bài ngữ pháp" : "bài đọc hiểu";
}
