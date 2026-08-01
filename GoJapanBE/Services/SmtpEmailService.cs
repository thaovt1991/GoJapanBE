using GoJapanBE.Configuration;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace GoJapanBE.Services;

public class SmtpEmailService : IEmailService
{
    private readonly EmailSettings _settings;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IOptions<EmailSettings> settings, ILogger<SmtpEmailService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public Task SendOtpAsync(
        string toEmail,
        string otp,
        string? recipientName = null,
        CancellationToken cancellationToken = default) =>
        SendAsync(EmailTemplates.Otp(toEmail, otp, recipientName), cancellationToken);

    public Task SendCoursePaymentPendingAsync(
        string toEmail,
        string studentName,
        string courseName,
        string courseId,
        decimal price,
        string frontendUrl,
        CancellationToken cancellationToken = default) =>
        SendAsync(EmailTemplates.CoursePaymentPending(
            toEmail, studentName, courseName, courseId, price, frontendUrl), cancellationToken);

    public Task SendCourseApprovedAsync(
        string toEmail,
        string studentName,
        string courseName,
        string courseId,
        string frontendUrl,
        CancellationToken cancellationToken = default) =>
        SendAsync(EmailTemplates.CourseApproved(
            toEmail, studentName, courseName, courseId, frontendUrl), cancellationToken);

    public Task SendCourseRejectedAsync(
        string toEmail,
        string studentName,
        string courseName,
        string courseId,
        string frontendUrl,
        CancellationToken cancellationToken = default) =>
        SendAsync(EmailTemplates.CourseRejected(
            toEmail, studentName, courseName, courseId, frontendUrl), cancellationToken);

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message.To))
        {
            _logger.LogWarning("Bỏ qua gửi email — không có địa chỉ người nhận. Subject: {Subject}", message.Subject);
            return;
        }

        if (!_settings.Enabled)
        {
            LogMock(message);
            return;
        }

        if (string.IsNullOrWhiteSpace(_settings.FromAddress) ||
            string.IsNullOrWhiteSpace(_settings.SmtpHost))
        {
            _logger.LogError("EmailSettings chưa đủ cấu hình (FromAddress/SmtpHost). Subject: {Subject}", message.Subject);
            return;
        }

        var mime = BuildMimeMessage(message);
        await SendCoreAsync(mime, cancellationToken, $"To: {message.To}");
    }

    public async Task SendManyAsync(BulkEmailMessage message, CancellationToken cancellationToken = default)
    {
        var recipients = message.To
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (recipients.Count == 0)
        {
            _logger.LogWarning("Bỏ qua gửi email nhiều người — danh sách To rỗng. Subject: {Subject}", message.Subject);
            return;
        }

        if (!_settings.Enabled)
        {
            LogMock(message.Subject, recipients, Array.Empty<string>(), message.PlainText);
            return;
        }

        if (string.IsNullOrWhiteSpace(_settings.FromAddress) ||
            string.IsNullOrWhiteSpace(_settings.SmtpHost))
        {
            _logger.LogError("EmailSettings chưa đủ cấu hình (FromAddress/SmtpHost). Subject: {Subject}", message.Subject);
            return;
        }

        var mime = BuildMimeMessage(message);
        await SendCoreAsync(mime, cancellationToken, $"ToCount: {recipients.Count}");
    }

    public async Task SendWithBccAsync(BccEmailMessage message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message.To))
        {
            _logger.LogWarning("Bỏ qua gửi email BCC — To rỗng. Subject: {Subject}", message.Subject);
            return;
        }

        var bccList = message.Bcc
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (bccList.Count == 0)
        {
            await SendAsync(new EmailMessage(message.To, message.Subject, message.PlainText, message.HtmlBody), cancellationToken);
            return;
        }

        if (!_settings.Enabled)
        {
            LogMock(message.Subject, new[] { message.To.Trim() }, bccList, message.PlainText);
            return;
        }

        if (string.IsNullOrWhiteSpace(_settings.FromAddress) ||
            string.IsNullOrWhiteSpace(_settings.SmtpHost))
        {
            _logger.LogError("EmailSettings chưa đủ cấu hình (FromAddress/SmtpHost). Subject: {Subject}", message.Subject);
            return;
        }

        var mime = BuildMimeMessage(message);
        await SendCoreAsync(mime, cancellationToken, $"To: {message.To}, BccCount: {bccList.Count}");
    }

    private async Task SendCoreAsync(MimeMessage mime, CancellationToken cancellationToken, string recipientInfo)
    {
        try
        {
            using var client = new SmtpClient();
            var secureOption = _settings.EnableSsl
                ? SecureSocketOptions.StartTls
                : SecureSocketOptions.Auto;

            await client.ConnectAsync(_settings.SmtpHost, _settings.SmtpPort, secureOption, cancellationToken);

            if (!string.IsNullOrWhiteSpace(_settings.Username))
            {
                await client.AuthenticateAsync(_settings.Username, _settings.Password, cancellationToken);
            }

            await client.SendAsync(mime, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            _logger.LogInformation("Đã gửi email thành công. {RecipientInfo}. Subject: {Subject}", recipientInfo, mime.Subject);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Gửi email thất bại. {RecipientInfo}. Subject: {Subject}", recipientInfo, mime.Subject);
            throw;
        }
    }

    private MimeMessage BuildMimeMessage(EmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To.Trim()));
        mime.Subject = message.Subject;

        var builder = new BodyBuilder
        {
            TextBody = message.PlainText
        };

        if (!string.IsNullOrWhiteSpace(message.HtmlBody))
        {
            builder.HtmlBody = message.HtmlBody;
        }

        mime.Body = builder.ToMessageBody();
        return mime;
    }

    private MimeMessage BuildMimeMessage(BulkEmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
        foreach (var to in message.To.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            mime.To.Add(MailboxAddress.Parse(to));
        }
        mime.Subject = message.Subject;

        var builder = new BodyBuilder
        {
            TextBody = message.PlainText
        };
        if (!string.IsNullOrWhiteSpace(message.HtmlBody))
        {
            builder.HtmlBody = message.HtmlBody;
        }
        mime.Body = builder.ToMessageBody();
        return mime;
    }

    private MimeMessage BuildMimeMessage(BccEmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To.Trim()));
        foreach (var bcc in message.Bcc.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            mime.Bcc.Add(MailboxAddress.Parse(bcc));
        }
        mime.Subject = message.Subject;

        var builder = new BodyBuilder
        {
            TextBody = message.PlainText
        };
        if (!string.IsNullOrWhiteSpace(message.HtmlBody))
        {
            builder.HtmlBody = message.HtmlBody;
        }
        mime.Body = builder.ToMessageBody();
        return mime;
    }

    private void LogMock(EmailMessage message)
    {
        _logger.LogInformation(
            "[EMAIL MOCK — Enabled=false] To: {To} | Subject: {Subject}\n{PlainText}",
            message.To,
            message.Subject,
            message.PlainText);

        Console.WriteLine($"📧 [EMAIL MOCK] → {message.To}");
        Console.WriteLine($"   Subject: {message.Subject}");
        Console.WriteLine($"   {message.PlainText.ReplaceLineEndings(" ")}");
    }

    private void LogMock(string subject, IEnumerable<string> toList, IEnumerable<string> bccList, string plainText)
    {
        var to = string.Join(", ", toList);
        var bcc = string.Join(", ", bccList);
        _logger.LogInformation(
            "[EMAIL MOCK — Enabled=false] To: {To} | Bcc: {Bcc} | Subject: {Subject}\n{PlainText}",
            to,
            string.IsNullOrWhiteSpace(bcc) ? "-" : bcc,
            subject,
            plainText);

        Console.WriteLine($"📧 [EMAIL MOCK] → To: {to}");
        if (!string.IsNullOrWhiteSpace(bcc))
        {
            Console.WriteLine($"   Bcc: {bcc}");
        }
        Console.WriteLine($"   Subject: {subject}");
        Console.WriteLine($"   {plainText.ReplaceLineEndings(" ")}");
    }
}
