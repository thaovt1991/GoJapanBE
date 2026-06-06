namespace GoJapanBE.Configuration;

public class MongoDbSettings
{
    public string ConnectionString { get; set; } = string.Empty;

    public string DatabaseName { get; set; } = string.Empty;
}

public class JwtSettings
{
    public string SecretKey { get; set; } = string.Empty;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    public int ExpirationHours { get; set; } = 24;
}

/// <summary>Cấu hình Cloudinary — lấy từ https://cloudinary.com/console</summary>
public class CloudinarySettings
{
    public string CloudName { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public string ApiSecret { get; set; } = string.Empty;

    /// <summary>Thư mục gốc trên Cloudinary, mỗi khóa học là subfolder: {RootFolder}/courses/{courseId}</summary>
    public string RootFolder { get; set; } = "gojapan";
}

public class AppSettings
{
    /// <summary>URL frontend để tạo link chia sẻ file (VD: http://localhost:4200)</summary>
    public string FrontendUrl { get; set; } = "http://localhost:4200";
}
