using ApniDukan.Application.IServices;
using ApniDukan.Domain.DTOs.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApniDukan.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class UserController : ControllerBase
    {
        private readonly IUserService userService;

        public UserController(IUserService userService)
        {
            this.userService = userService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllUsers([FromQuery] UserFilterRequest filter, CancellationToken cancellationToken)
        {
            var result = await userService.GetAllUsers(filter, cancellationToken);
            if (result.Success != true)
            {
                return StatusCode(result.StatusCode, result);
            }

            return Ok(result);
        }
    }
}
