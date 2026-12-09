namespace GoJapanBE.DTOs;

/// <summary>Một khung giờ (UTC) của buổi học — FE tự trải lịch lặp thành danh sách khung giờ.</summary>
public record LiveSessionSlotRequest(
    DateTime StartAt,
    DateTime EndAt);

/// <summary>Tạo một hoặc nhiều buổi học (lịch lặp) với cùng thông tin chung.</summary>
public record CreateLiveSessionsRequest(
    string CourseId,
    string Title,
    string? Description,
    string? Teacher,
    string MeetingUrl,
    int Capacity,
    List<LiveSessionSlotRequest> Slots);

public record UpdateLiveSessionRequest(
    string Title,
    string? Description,
    string? Teacher,
    string MeetingUrl,
    int Capacity,
    DateTime StartAt,
    DateTime EndAt);

/// <summary>Buổi học phía Admin — có đầy đủ link và mã chuỗi.</summary>
public record AdminLiveSessionDto(
    string Id,
    string CourseId,
    string CourseTitle,
    string Title,
    string Description,
    string Teacher,
    DateTime StartAt,
    DateTime EndAt,
    string MeetingUrl,
    int Capacity,
    int RegisteredCount,
    bool IsCancelled,
    string? SeriesId);

/// <summary>Buổi học phía học viên — MeetingUrl chỉ có khi đã đăng ký và buổi chưa bị hủy.</summary>
public record StudentLiveSessionDto(
    string Id,
    string CourseId,
    string CourseTitle,
    string Title,
    string Description,
    string Teacher,
    DateTime StartAt,
    DateTime EndAt,
    int Capacity,
    int RegisteredCount,
    bool IsCancelled,
    bool IsRegistered,
    string? MeetingUrl);

public record LiveSessionAttendeeDto(
    string UserId,
    string FullName,
    DateTime RegisteredAt);
