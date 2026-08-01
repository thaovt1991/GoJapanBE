namespace GoJapanBE.Services;

/// <summary>
/// Service sinh và gửi mã OTP.
/// Email OTP dùng <see cref="IEmailService"/> (SMTP / mock khi tắt).
/// SMS vẫn giả lập — tích hợp Twilio sau.
/// </summary>
public interface IOtpService
{
    string GenerateOtp();
    Task SendEmailOtpAsync(string email, string otp, string? recipientName = null);
    Task SendSmsOtpAsync(string phoneNumber, string otp);
}

public class OtpService : IOtpService
{
    private readonly IEmailService _emailService;
    private readonly ILogger<OtpService> _logger;

    public OtpService(IEmailService emailService, ILogger<OtpService> logger)
    {
        _emailService = emailService;
        _logger = logger;
    }

    public string GenerateOtp() =>
        Random.Shared.Next(100000, 1000000).ToString();

    public Task SendEmailOtpAsync(string email, string otp, string? recipientName = null) =>
        _emailService.SendOtpAsync(email, otp, recipientName);

    public Task SendSmsOtpAsync(string phoneNumber, string otp)
    {
        /*
         * SMS OTP — tích hợp Twilio khi cần:
         *   TwilioClient.Init(accountSid, authToken);
         *   await MessageResource.CreateAsync(...);
         */
        _logger.LogInformation("[GIẢ LẬP SMS OTP] Gửi tới {Phone}: Mã OTP = {Otp}", phoneNumber, otp);
        Console.WriteLine($"📱 [SMS OTP] → {phoneNumber} | Mã: {otp}");
        return Task.CompletedTask;
    }
}
