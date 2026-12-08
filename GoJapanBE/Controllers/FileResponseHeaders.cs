using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace GoJapanBE.Controllers;

/// <summary>Header Content-Disposition an toàn cho tên file tiếng Việt / tiếng Nhật.</summary>
public static class FileResponseHeaders
{
    /// <summary>
    /// Đặt "Content-Disposition: inline" để trình duyệt xem trực tiếp.
    /// Kestrel từ chối ký tự non-ASCII trong header → ghi tên file có dấu nguyên văn sẽ làm request lỗi.
    /// SetHttpFileName ghi cả filename (bản ASCII) và filename*=UTF-8''... (bản đầy đủ, đã mã hóa).
    /// </summary>
    public static void SetInline(HttpResponse response, string fileName)
    {
        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName(fileName);
        response.Headers[HeaderNames.ContentDisposition] = disposition.ToString();
    }
}
