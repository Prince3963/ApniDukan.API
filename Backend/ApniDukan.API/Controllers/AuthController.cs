using ApniDukan.Application.IServices;
using ApniDukan.Domain.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApniDukan.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService authService;
        public AuthController(IAuthService authService)
        {
            this.authService = authService;
        }

        [HttpPost("register/admin")]
        public async Task<IActionResult> RegisterAdmin([FromBody] AdminRegisterRequest registerDto, CancellationToken cancellationToken)
        {
            var result = await authService.RegisterAdmin(registerDto, cancellationToken);
            if (result.Success != true)
            {
                return StatusCode(result.StatusCode, result);
            }

            return Ok(result);
        }

        [HttpPost("login/admin")]
        public async Task<IActionResult> LoginAdmin([FromBody] AdminLoginRequest loginDto, CancellationToken cancellationToken)
        {
            var result = await authService.LoginAdmin(loginDto, cancellationToken);
            if (result.Success != true)
            {
                return StatusCode(result.StatusCode, result);
            }

            if (result.Data != null)
            {
                var (rawRefreshToken, refreshExpiresAt) = await authService.IssueRefreshTokenAsync(result.Data.UserId, cancellationToken);
                SetRefreshTokenCookie(rawRefreshToken, refreshExpiresAt);
            }

            return Ok(result);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("register/shop-owner")]
        public async Task<IActionResult> RegisterShopOwner([FromBody] ShopOwnerRegisterRequest registerDto, CancellationToken cancellationToken)
        {
            var result = await authService.RegisterShopOwners(registerDto, cancellationToken);
            if (result.Success != true)
            {
                return StatusCode(result.StatusCode, result);
            }

            return Ok(result);
        }

        [HttpPost("register/user")]
        public async Task<IActionResult> RegisterUser([FromBody] UserRegisterRequest registerDto, CancellationToken cancellationToken)
        {
            var result = await authService.RegisterUser(registerDto, cancellationToken);
            if (result.Success != true)
            {
                return StatusCode(result.StatusCode, result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Shared login endpoint for User and ShopOwner roles.
        /// </summary>
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest loginDto, CancellationToken cancellationToken)
        {

            var result = await authService.Login(loginDto, cancellationToken);
            if (result.Success != true)
            {
                return StatusCode(result.StatusCode, result);
            }

            if (result.Data != null)
            {
                var (rawRefreshToken, refreshExpiresAt) = await authService.IssueRefreshTokenAsync(result.Data.UserId, cancellationToken);
                SetRefreshTokenCookie(rawRefreshToken, refreshExpiresAt);
            }

            return Ok(result);
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken)
        {
            var result = await authService.ForgotPassword(request, cancellationToken);
            if (result.Success != true)
            {
                return StatusCode(result.StatusCode, result);
            }

            return Ok(result);
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
        {
            var result = await authService.ResetPassword(request, cancellationToken);
            if (result.Success != true)
            {
                return StatusCode(result.StatusCode, result);
            }

            return Ok(result);
        }

        [HttpPost("refresh-token")]
        public async Task<IActionResult> RefreshToken(CancellationToken cancellationToken)
        {
            if (!Request.Headers.TryGetValue("X-Requested-With", out var requestedWith) || requestedWith != "XMLHttpRequest")
            {
                return StatusCode(StatusCodes.Status403Forbidden,
                    ApniDukan.Application.HttpResponse.HttpResponse<object>.FailureResponse("CSRF validation failed.", StatusCodes.Status403Forbidden));
            }

            var refreshToken = Request.Cookies["refreshToken"];
            var (result, newRawRefreshToken, newRefreshExpiresAt) = await authService.RefreshTokenAsync(refreshToken ?? string.Empty, cancellationToken);

            if (result.Success != true)
            {
                ClearRefreshTokenCookie();
                return StatusCode(result.StatusCode, result);
            }

            if (!string.IsNullOrEmpty(newRawRefreshToken) && newRefreshExpiresAt.HasValue)
            {
                SetRefreshTokenCookie(newRawRefreshToken, newRefreshExpiresAt.Value);
            }

            return Ok(result);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout(CancellationToken cancellationToken)
        {
            if (!Request.Headers.TryGetValue("X-Requested-With", out var requestedWith) || requestedWith != "XMLHttpRequest")
            {
                return StatusCode(StatusCodes.Status403Forbidden,
                    ApniDukan.Application.HttpResponse.HttpResponse<object>.FailureResponse("CSRF validation failed.", StatusCodes.Status403Forbidden));
            }

            var refreshToken = Request.Cookies["refreshToken"];
            var result = await authService.RevokeRefreshTokenAsync(refreshToken ?? string.Empty, cancellationToken);
            ClearRefreshTokenCookie();

            return Ok(result);
        }

        private void SetRefreshTokenCookie(string token, DateTime expiresAt)
        {
            Response.Cookies.Append("refreshToken", token, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                Expires = expiresAt,
                Path = "/api/Auth"
            });
        }

        private void ClearRefreshTokenCookie()
        {
            Response.Cookies.Delete("refreshToken", new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                Path = "/api/Auth"
            });
        }
    }
}
