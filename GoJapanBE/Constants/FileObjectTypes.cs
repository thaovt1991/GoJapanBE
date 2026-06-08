namespace GoJapanBE.Constants;

/// <summary>Kiểu đối tượng mà file được gắn vào (ObjectType trong CourseFile).</summary>
public static class FileObjectTypes
{
    public const string Course = "Course";
    public const string Lesson = "Lesson";

    public static bool IsValid(string? objectType) =>
        objectType is Course or Lesson;
}
