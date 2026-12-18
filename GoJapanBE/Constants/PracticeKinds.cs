namespace GoJapanBE.Constants;

/// <summary>Loại bài tập học viên nộp: luyện nghe + các loại <see cref="StudyArticleKinds"/>.</summary>
public static class PracticeKinds
{
    public const string Listening = "listening";

    /// <summary>Ràng buộc route cho tham số {kind} của API làm / nộp bài tập.</summary>
    public const string RouteConstraint = "regex(^(listening|reading|grammar|kanji-exercise)$)";

    public static bool IsValid(string? kind) => kind == Listening || StudyArticleKinds.IsValid(kind);

    public static string Label(string kind) => kind == Listening ? "bài luyện nghe" : StudyArticleKinds.Label(kind);

    /// <summary>Thời gian làm bài tối đa (phút).</summary>
    public const int MaxTimeLimitMinutes = 300;

    /// <summary>Cho phép nộp trễ vài giây so với hạn (độ trễ mạng) mà không tính là quá giờ.</summary>
    public const int SubmitGraceSeconds = 15;
}
