namespace GoJapanBE.Services;

/// <summary>
/// Service sinh và gửi mã OTP.
/// Hiện tại dùng giả lập (log Console). Khi triển khai production,
/// thay thế bằng Twilio (SMS) hoặc SMTP/SendGrid (Email).
/// </summary>
public interface IOtpService
{
    /// <summary>Sinh mã OTP ngẫu nhiên 6 chữ số.</summary>
    string GenerateOtp();

    /// <summary>Gửi OTP qua Email (giả lập).</summary>
    Task SendEmailOtpAsync(string email, string otp);

    /// <summary>Gửi OTP qua SMS (giả lập).</summary>
    Task SendSmsOtpAsync(string phoneNumber, string otp);
}

public class OtpService : IOtpService
{
    private readonly ILogger<OtpService> _logger;

    public OtpService(ILogger<OtpService> logger)
    {
        _logger = logger;
    }

    public string GenerateOtp()
    {
        // Random.Shared: thread-safe, không cần khóa (lock) như Random cũ
        // Next(100000, 1000000) → số nguyên từ 100000 đến 999999 (luôn đủ 6 chữ số)
        return Random.Shared.Next(100000, 1000000).ToString();
    }

    public Task SendEmailOtpAsync(string email, string otp)
    {
        /*
         * ═══════════════════════════════════════════════════════════════
         * GIẢ LẬP GỬI EMAIL OTP — Cấu hình thật với SMTP / SendGrid:
         * ═══════════════════════════════════════════════════════════════
         *
         * CÁCH 1 — SMTP (Gmail, Outlook, mail server riêng):
         *   builder.Services.Configure<SmtpSettings>(config.GetSection("Smtp"));
         *   Dùng System.Net.Mail.SmtpClient hoặc thư viện MailKit:
         *     var client = new SmtpClient("smtp.gmail.com", 587);
         *     client.EnableSsl = true;
         *     client.Credentials = new NetworkCredential("your@gmail.com", "app-password");
         *     await client.SendMailAsync(new MailMessage(from, email, "Mã OTP GoJapan", body));
         *
         * CÁCH 2 — SendGrid (khuyên dùng production):
         *   NuGet: SendGrid
         *   var client = new SendGridClient(apiKey);
         *   var msg = MailHelper.CreateSingleEmail(from, to, subject, plainText, htmlContent);
         *   await client.SendEmailAsync(msg);
         *
         * CÁCH 3 — Azure Communication Services Email
         * ═══════════════════════════════════════════════════════════════
         */
        _logger.LogInformation("[GIẢ LẬP EMAIL OTP] Gửi tới {Email}: Mã OTP = {Otp}", email, otp);
        Console.WriteLine($"📧 [EMAIL OTP] → {email} | Mã: {otp}");
        return Task.CompletedTask;
    }

    public Task SendSmsOtpAsync(string phoneNumber, string otp)
    {
        /*
         * ═══════════════════════════════════════════════════════════════
         * GIẢ LẬP GỬI SMS OTP — Cấu hình thật với Twilio:
         * ═══════════════════════════════════════════════════════════════
         *
         *   NuGet: Twilio
         *   TwilioClient.Init(accountSid, authToken);
         *   var message = await MessageResource.CreateAsync(
         *       body: $"Mã OTP GoJapan của bạn: {otp}. Hết hạn sau 5 phút.",
         *       from: new PhoneNumber("+84xxxxxxxxx"),  // Số Twilio đã mua
         *       to:   new PhoneNumber(phoneNumber)
         *   );
         *
         * Lưu ý: Cần đăng ký tài khoản Twilio, xác minh số điện thoại,
         * và cấu hình AccountSid + AuthToken trong appsettings.json / User Secrets.
         * ═══════════════════════════════════════════════════════════════
         */
        _logger.LogInformation("[GIẢ LẬP SMS OTP] Gửi tới {Phone}: Mã OTP = {Otp}", phoneNumber, otp);
        Console.WriteLine($"📱 [SMS OTP] → {phoneNumber} | Mã: {otp}");
        return Task.CompletedTask;
    }
}
