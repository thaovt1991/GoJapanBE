namespace GoJapanBE.DTOs;

public record ChatMessageDto(
    string Id,
    string SenderId,
    string ReceiverId,
    string Content,
    DateTime Timestamp,
    bool IsFromBot);

public record ChatContactDto(
    string UserId,
    string? Username,
    string? FullName,
    bool IsOnline,
    DateTime? LastMessageAt,
    string? AvatarUrl = null);
