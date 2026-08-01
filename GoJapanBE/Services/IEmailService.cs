namespace GoJapanBE.Services;

public record EmailMessage(
    string To,
    string Subject,
    string PlainText,
    string? HtmlBody = null);

public record BulkEmailMessage(
    IReadOnlyCollection<string> To,
    string Subject,
    string PlainText,
    string? HtmlBody = null);

public record BccEmailMessage(
    string To,
    IReadOnlyCollection<string> Bcc,
    string Subject,
    string PlainText,
    string? HtmlBody = null);

/// <summary>
/// Gửi email transactional: OTP, thông báo đóng học phí, phê duyệt khóa học.
/// </summary>
public interface IEmailService
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
    Task SendManyAsync(BulkEmailMessage message, CancellationToken cancellationToken = default);
    Task SendWithBccAsync(BccEmailMessage message, CancellationToken cancellationToken = default);

    Task SendOtpAsync(
        string toEmail,
        string otp,
        string? recipientName = null,
        CancellationToken cancellationToken = default);

    /// <summary>Học viên vừa gửi đơn đăng ký — nhắc chuyển khoản / chờ duyệt.</summary>
    Task SendCoursePaymentPendingAsync(
        string toEmail,
        string studentName,
        string courseName,
        string courseId,
        decimal price,
        string frontendUrl,
        CancellationToken cancellationToken = default);

    Task SendCourseApprovedAsync(
        string toEmail,
        string studentName,
        string courseName,
        string courseId,
        string frontendUrl,
        CancellationToken cancellationToken = default);

    Task SendCourseRejectedAsync(
        string toEmail,
        string studentName,
        string courseName,
        string courseId,
        string frontendUrl,
        CancellationToken cancellationToken = default);
}
