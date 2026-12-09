namespace GoJapanBE.DTOs;

/// <summary>Ảnh vừa upload để chèn vào nội dung bài học dạng ![ảnh](Url).</summary>
public record LessonContentImageDto(string Url, string PublicId, string FileName);
