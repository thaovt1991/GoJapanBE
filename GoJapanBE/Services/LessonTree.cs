using GoJapanBE.Models;

namespace GoJapanBE.Services;

/// <summary>
/// Cây bài học: bài học lưu thành mảng phẳng, mỗi bài trỏ tới bài cha qua ParentLessonId
/// (null = bài cấp 1). Order là thứ tự trong cùng một cha. Tối đa <see cref="MaxDepth"/> cấp.
/// </summary>
public static class LessonTree
{
    public const int MaxDepth = 4;

    /// <summary>Một bài học trong request trước khi gán LessonId thật.</summary>
    /// <param name="ExistingId">LessonId đã có trên server (null/rỗng = bài mới).</param>
    /// <param name="ClientKey">Id tạm do FE sinh cho bài mới, để bài con tham chiếu tới.</param>
    /// <param name="ParentRef">LessonId thật hoặc ClientKey của bài cha (null/rỗng = bài cấp 1).</param>
    public record Item(string? ExistingId, string? ClientKey, string? ParentRef, Lesson Lesson);

    /// <summary>
    /// Gán LessonId, chuyển ParentRef (id thật hoặc ClientKey) sang LessonId thật,
    /// kiểm tra cha tồn tại / không vòng lặp / không quá MaxDepth cấp. Trả về danh sách theo thứ tự đọc của cây.
    /// </summary>
    public static (List<Lesson>? Lessons, string? Error) Build(IReadOnlyList<Item> items)
    {
        var refToId = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var item in items)
        {
            var id = string.IsNullOrWhiteSpace(item.ExistingId)
                ? Guid.NewGuid().ToString()
                : item.ExistingId.Trim();

            if (refToId.ContainsKey(id))
                return (null, $"Bài học \"{item.Lesson.Title}\" bị trùng mã.");

            item.Lesson.LessonId = id;
            refToId[id] = id;

            var key = item.ClientKey?.Trim();
            if (!string.IsNullOrEmpty(key) && key != id)
            {
                if (refToId.ContainsKey(key))
                    return (null, $"Bài học \"{item.Lesson.Title}\" bị trùng mã tạm.");
                refToId[key] = id;
            }
        }

        foreach (var item in items)
        {
            var parentRef = item.ParentRef?.Trim();
            if (string.IsNullOrEmpty(parentRef))
            {
                item.Lesson.ParentLessonId = null;
                continue;
            }

            if (!refToId.TryGetValue(parentRef, out var parentId))
                return (null, $"Không tìm thấy mục cha của bài học \"{item.Lesson.Title}\".");
            if (parentId == item.Lesson.LessonId)
                return (null, $"Bài học \"{item.Lesson.Title}\" không thể là mục cha của chính nó.");

            item.Lesson.ParentLessonId = parentId;
        }

        var lessons = items.Select(i => i.Lesson).ToList();
        var byId = lessons.ToDictionary(l => l.LessonId);

        foreach (var lesson in lessons)
        {
            var depth = 1;
            var visited = new HashSet<string> { lesson.LessonId };
            var current = lesson;
            while (current.ParentLessonId is { } parentId)
            {
                if (!visited.Add(parentId))
                    return (null, $"Cây bài học bị vòng lặp tại bài \"{lesson.Title}\".");
                current = byId[parentId];
                depth++;
                if (depth > MaxDepth)
                    return (null, $"Bài học \"{lesson.Title}\" vượt quá {MaxDepth} cấp. Mỗi bài chỉ được lồng tối đa {MaxDepth} cấp.");
            }
        }

        return (OrderByTree(lessons), null);
    }

    /// <summary>
    /// Sắp bài học theo thứ tự đọc của cây (cha trước, rồi các con theo Order).
    /// Bài có ParentLessonId không tồn tại được coi là bài cấp 1 để không bị mất.
    /// </summary>
    public static List<Lesson> OrderByTree(IEnumerable<Lesson> source)
    {
        var lessons = source.ToList();
        var ids = lessons.Select(l => l.LessonId).ToHashSet();
        var children = lessons
            .GroupBy(l => l.ParentLessonId is { } p && ids.Contains(p) ? p : string.Empty)
            .ToDictionary(g => g.Key, g => g.OrderBy(l => l.Order).ToList());

        var result = new List<Lesson>(lessons.Count);
        var visited = new HashSet<string>();

        void Visit(string parentKey)
        {
            if (!children.TryGetValue(parentKey, out var kids)) return;
            foreach (var kid in kids)
            {
                if (!visited.Add(kid.LessonId)) continue;
                result.Add(kid);
                Visit(kid.LessonId);
            }
        }

        Visit(string.Empty);
        // Dữ liệu lỗi (vòng lặp) — vẫn trả về để không mất bài
        result.AddRange(lessons.Where(l => !visited.Contains(l.LessonId)).OrderBy(l => l.Order));
        return result;
    }
}
