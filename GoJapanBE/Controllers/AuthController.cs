using GoJapanBE.Constants;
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

    public AuthController(IUserService userService, IJwtTokenService jwtTokenService)
    {
        _userService = userService;
        _jwtTokenService = jwtTokenService;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var (success, error, _) = await _userService.RegisterAsync(request);
        if (!success)
            return BadRequest(new ApiErrorResponse(error!));

        return Ok(new { message = "Đăng ký thành công. Vui lòng đăng nhập." });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var (success, error, response) = await _userService.LoginAsync(request);
        if (!success)
            return Unauthorized(new ApiErrorResponse(error!));

        var user = await _userService.GetByIdAsync(response!.UserId);
        if (user is null)
            return Unauthorized(new ApiErrorResponse("Không tìm thấy người dùng."));

        var token = _jwtTokenService.GenerateToken(user);
        return Ok(new AuthResponse(token, user.Id, user.Username, user.Role));
    }
}
