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
                return BadRequest(result);
            }

            return Ok(result);
        }

        [HttpPost("login/admin")]
        public async Task<IActionResult> LoginAdmin([FromBody] AdminLoginRequest loginDto, CancellationToken cancellationToken)
        {
            var result = await authService.LoginAdmin(loginDto, cancellationToken);
            if (result.Success != true)
            {
                return BadRequest(result);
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
                return BadRequest(result);
            }

            return Ok(result);
        }

        [HttpPost("register/user")]
        public async Task<IActionResult> RegisterUser([FromBody] UserRegisterRequest registerDto, CancellationToken cancellationToken)
        {
            var result = await authService.RegisterUser(registerDto, cancellationToken);
            if (result.Success != true)
            {
                return BadRequest(result);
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
                return BadRequest(result);
            }

            return Ok(result);
        }
    }
}
