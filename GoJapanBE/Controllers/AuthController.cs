using GoJapanBE.DTOs;
using GoJapanBE.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoJapanBE.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IRsaService _rsaService;

    public AuthController(
        IUserService userService,
        IJwtTokenService jwtTokenService,
        IRsaService rsaService)
    {
        _userService = userService;
        _jwtTokenService = jwtTokenService;
        _rsaService = rsaService;
    }

    [HttpGet("public-key")]
    [AllowAnonymous]
    public IActionResult GetPublicKey()
    {
        return Ok(new { publicKey = _rsaService.GetPublicKeyPem() });
    }

    /// <summary>
    /// Đăng ký tài khoản mới + gửi OTP qua Email hoặc SMS.
    /// User được lưu với IsVerified=false, cần gọi verify-otp trước khi login.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        // Giải mã mật khẩu RSA từ Frontend trước khi xử lý
        string plainPassword;
        try
        {
            plainPassword = _rsaService.Decrypt(request.Password);
        }
        catch
        {
            return BadRequest(new ApiErrorResponse("Không thể giải mã mật khẩu."));
        }

        var decryptedRequest = request with { Password = plainPassword };
        var (success, error, response) = await _userService.RegisterAsync(decryptedRequest);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(response);
    }

    /// <summary>
    /// Xác thực OTP sau đăng ký. Kích hoạt tài khoản (IsVerified=true).
    /// </summary>
    [HttpPost("verify-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request)
    {
        var (success, error) = await _userService.VerifyOtpAsync(request);

        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Xác thực OTP thành công! Bạn có thể đăng nhập ngay." });
    }

    /// <summary>
    /// Đăng nhập — chỉ thành công khi IsVerified == true.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        string plainPassword;
        try
        {
            plainPassword = _rsaService.Decrypt(request.Password);
        }
        catch
        {
            return BadRequest(new ApiErrorResponse("Không thể giải mã mật khẩu."));
        }

        var decryptedRequest = request with { Password = plainPassword };
        var (success, error, response) = await _userService.LoginAsync(decryptedRequest);

        if (!success)
            return Unauthorized(new ApiErrorResponse(error!));

        var user = await _userService.GetByIdAsync(response!.UserId);
        if (user is null)
            return Unauthorized(new ApiErrorResponse("Không tìm thấy người dùng."));

        var token = _jwtTokenService.GenerateToken(user);
        return Ok(new AuthResponse(token, user.Id, user.Username, user.Role));
    }

    /// <summary>
    /// Đổi mật khẩu cho user đang đăng nhập. Cả 2 mật khẩu được mã hóa RSA từ Frontend.
    /// </summary>
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(new ApiErrorResponse("Token không hợp lệ."));

        string currentPassword;
        string newPassword;
        try
        {
            currentPassword = _rsaService.Decrypt(request.CurrentPassword);
            newPassword = _rsaService.Decrypt(request.NewPassword);
        }
        catch
        {
            return BadRequest(new ApiErrorResponse("Không thể giải mã mật khẩu."));
        }

        var (success, error) = await _userService.ChangePasswordAsync(userId, currentPassword, newPassword);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đổi mật khẩu thành công. Vui lòng đăng nhập lại." });
    }
}
