namespace GoJapanBE.Configuration;

/// <summary>
/// Cấu hình gửi email qua SMTP (Gmail, Outlook, SendGrid SMTP relay, v.v.).
/// Đặt <see cref="Enabled"/> = true và điền thông tin SMTP trước khi triển khai production.
/// </summary>
public class EmailSettings
{
    /// <summary>Bật gửi SMTP thật. false = chỉ ghi log (phù hợp dev).</summary>
    public bool Enabled { get; set; }

    public string FromAddress { get; set; } = "noreply@gojapan.com";

    public string FromName { get; set; } = "GoJapan";

    public string SmtpHost { get; set; } = "smtp.gmail.com";

    public int SmtpPort { get; set; } = 587;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public bool EnableSsl { get; set; } = true;
}
