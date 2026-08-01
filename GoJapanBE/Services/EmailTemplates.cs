using System.Globalization;
using System.Net;

namespace GoJapanBE.Services;

internal static class EmailTemplates
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    public static EmailMessage Otp(string toEmail, string otp, string? recipientName)
    {
        var greeting = string.IsNullOrWhiteSpace(recipientName) ? "Xin chào" : $"Xin chào {recipientName}";
        var subject = "Mã OTP xác thực tài khoản GoJapan";
        var plain = $"""
            {greeting},

            Mã OTP của bạn là: {otp}
            Mã có hiệu lực trong 5 phút. Không chia sẻ mã này với bất kỳ ai.

            Trân trọng,
            GoJapan
            """;

        var html = WrapHtml($"""
            <p>{WebUtility.HtmlEncode(greeting)},</p>
            <p>Mã OTP xác thực tài khoản của bạn:</p>
            <p style="font-size:28px;font-weight:bold;letter-spacing:4px;color:#2563eb;">{WebUtility.HtmlEncode(otp)}</p>
            <p>Mã có hiệu lực trong <strong>5 phút</strong>. Không chia sẻ mã này với bất kỳ ai.</p>
            """);

        return new EmailMessage(toEmail, subject, plain, html);
    }

    public static EmailMessage CoursePaymentPending(
        string toEmail,
        string studentName,
        string courseName,
        string courseId,
        decimal price,
        string frontendUrl)
    {
        var priceText = FormatVnd(price);
        var subject = $"GoJapan — Xác nhận đăng ký khóa {courseId}";
        var plain = $"""
            Xin chào {studentName},

            Bạn đã gửi đơn đăng ký khóa học:
            - Khóa: {courseName} ({courseId})
            - Học phí: {priceText}

            Vui lòng hoàn tất thanh toán theo hướng dẫn của Admin. Sau khi xác nhận, bạn sẽ nhận email phê duyệt và có thể vào học.

            Xem khóa học: {frontendUrl.TrimEnd('/')}/courses

            Trân trọng,
            GoJapan
            """;

        var html = WrapHtml($"""
            <p>Xin chào <strong>{WebUtility.HtmlEncode(studentName)}</strong>,</p>
            <p>Bạn đã gửi đơn đăng ký khóa học thành công.</p>
            <table style="width:100%;border-collapse:collapse;margin:16px 0;">
              <tr><td style="padding:8px;border:1px solid #e2e8f0;">Khóa học</td><td style="padding:8px;border:1px solid #e2e8f0;"><strong>{WebUtility.HtmlEncode(courseName)}</strong> ({WebUtility.HtmlEncode(courseId)})</td></tr>
              <tr><td style="padding:8px;border:1px solid #e2e8f0;">Học phí</td><td style="padding:8px;border:1px solid #e2e8f0;color:#2563eb;font-weight:bold;">{WebUtility.HtmlEncode(priceText)}</td></tr>
              <tr><td style="padding:8px;border:1px solid #e2e8f0;">Trạng thái</td><td style="padding:8px;border:1px solid #e2e8f0;">Chờ Admin xác nhận thanh toán</td></tr>
            </table>
            <p>Vui lòng hoàn tất thanh toán theo hướng dẫn của Admin. Sau khi được duyệt, bạn sẽ nhận email thông báo và có thể vào học ngay.</p>
            <p><a href="{WebUtility.HtmlEncode(frontendUrl.TrimEnd('/') + "/courses")}" style="display:inline-block;padding:10px 18px;background:#2563eb;color:#fff;text-decoration:none;border-radius:8px;">Xem khóa học</a></p>
            """);

        return new EmailMessage(toEmail, subject, plain, html);
    }

    public static EmailMessage CourseApproved(
        string toEmail,
        string studentName,
        string courseName,
        string courseId,
        string frontendUrl)
    {
        var learnUrl = $"{frontendUrl.TrimEnd('/')}/learning-space/{courseId}";
        var subject = $"GoJapan — Khóa {courseId} đã được phê duyệt";
        var plain = $"""
            Xin chào {studentName},

            Chúc mừng! Khóa học "{courseName}" ({courseId}) đã được phê duyệt.
            Bạn có thể vào học ngay tại: {learnUrl}

            Trân trọng,
            GoJapan
            """;

        var html = WrapHtml($"""
            <p>Xin chào <strong>{WebUtility.HtmlEncode(studentName)}</strong>,</p>
            <p>🎉 Chúc mừng! Khóa học <strong>{WebUtility.HtmlEncode(courseName)}</strong> ({WebUtility.HtmlEncode(courseId)}) đã được phê duyệt.</p>
            <p>Bạn có thể vào học ngay:</p>
            <p><a href="{WebUtility.HtmlEncode(learnUrl)}" style="display:inline-block;padding:10px 18px;background:#16a34a;color:#fff;text-decoration:none;border-radius:8px;">Vào học ngay</a></p>
            """);

        return new EmailMessage(toEmail, subject, plain, html);
    }

    public static EmailMessage CourseRejected(
        string toEmail,
        string studentName,
        string courseName,
        string courseId,
        string frontendUrl)
    {
        var subject = $"GoJapan — Đơn đăng ký khóa {courseId} chưa được chấp thuận";
        var plain = $"""
            Xin chào {studentName},

            Yêu cầu đăng ký khóa "{courseName}" ({courseId}) chưa được chấp thuận.
            Vui lòng liên hệ Admin để biết thêm chi tiết hoặc gửi lại đơn tại: {frontendUrl.TrimEnd('/')}/courses

            Trân trọng,
            GoJapan
            """;

        var html = WrapHtml($"""
            <p>Xin chào <strong>{WebUtility.HtmlEncode(studentName)}</strong>,</p>
            <p>Yêu cầu đăng ký khóa <strong>{WebUtility.HtmlEncode(courseName)}</strong> ({WebUtility.HtmlEncode(courseId)}) chưa được chấp thuận.</p>
            <p>Vui lòng liên hệ Admin để biết thêm chi tiết hoặc đăng ký lại trên website.</p>
            <p><a href="{WebUtility.HtmlEncode(frontendUrl.TrimEnd('/') + "/courses")}" style="display:inline-block;padding:10px 18px;background:#64748b;color:#fff;text-decoration:none;border-radius:8px;">Xem khóa học</a></p>
            """);

        return new EmailMessage(toEmail, subject, plain, html);
    }

    private static string FormatVnd(decimal price) =>
        string.Format(Vi, "{0:N0} ₫", price);

    private static string WrapHtml(string body) =>
        $"""
        <!DOCTYPE html>
        <html lang="vi">
        <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
        <body style="font-family:Segoe UI,Arial,sans-serif;line-height:1.6;color:#0f172a;background:#f8fafc;margin:0;padding:24px;">
          <div style="max-width:560px;margin:0 auto;background:#fff;border:1px solid #e2e8f0;border-radius:12px;padding:24px;">
            <p style="margin-top:0;font-size:18px;font-weight:bold;color:#2563eb;">🇯🇵 GoJapan</p>
            {body}
            <hr style="border:none;border-top:1px solid #e2e8f0;margin:24px 0;">
            <p style="margin-bottom:0;font-size:12px;color:#64748b;">Email tự động từ hệ thống GoJapan. Vui lòng không trả lời email này.</p>
          </div>
        </body>
        </html>
        """;
}
