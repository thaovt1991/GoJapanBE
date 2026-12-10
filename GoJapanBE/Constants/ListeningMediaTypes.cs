namespace GoJapanBE.Constants;

/// <summary>Loại media của bài luyện nghe.</summary>
public static class ListeningMediaTypes
{
    public const string Audio = "audio";
    public const string Video = "video";

    /// <summary>Giá trị lạ / rỗng → audio.</summary>
    public static string Normalize(string? value) =>
        string.Equals(value?.Trim(), Video, StringComparison.OrdinalIgnoreCase) ? Video : Audio;
}
