namespace GoJapanBE.DTOs;

public record KnowledgeMediaDto(string Type, string Url, string? PublicId, string? FileName);

public record KnowledgePostSummaryDto(
    string Id,
    string Title,
    string Summary,
    string? CoverImageUrl,
    string AuthorName,
    int CommentCount,
    int MediaCount,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record KnowledgePostDto(
    string Id,
    string Title,
    string Summary,
    string Content,
    string? CoverImageUrl,
    List<KnowledgeMediaDto> Media,
    string AuthorName,
    int CommentCount,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record KnowledgePostPageDto(List<KnowledgePostSummaryDto> Items, long Total, int Page, int PageSize);

public class SaveKnowledgePostRequest
{
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? CoverImageUrl { get; set; }
    public List<KnowledgeMediaDto> Media { get; set; } = [];
}

public record KnowledgeCommentDto(
    string Id,
    string PostId,
    string UserId,
    string UserName,
    string Role,
    string Content,
    DateTime CreatedAt);

public class CreateKnowledgeCommentRequest
{
    public string Content { get; set; } = string.Empty;
}
