namespace GoJapanBE.DTOs;

public record CourseRegistrationDto(
    string Id,
    string UserId,
    string UserFullName,
    string CourseId,
    string CourseName,
    decimal Price,
    string Status,
    DateTime CreatedAt,
    DateTime? ApprovedAt);

public record StudentRegistrationSummaryDto(
    string CourseId,
    string Status);

public record PagedRegistrationsResult(
    IReadOnlyList<CourseRegistrationDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);
