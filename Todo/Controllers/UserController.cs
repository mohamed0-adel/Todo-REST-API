using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Todo.DTOS;
using Todo.Services;

namespace Todo.Controllers
{
    [EnableRateLimiting("Fixed")]
    [ApiController]
    [Route("api/[controller]")]
    public class UserController : ControllerBase
    {
        private readonly IUserService _userService;

        public UserController(IUserService userService)
        {
            _userService = userService;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDto loginDto , CancellationToken cancellation=default)
        {
            var result = await _userService.LoginAsync(loginDto, cancellation);
            if (result == null)
                return Unauthorized("Invalid email or password.");

            return Ok(result);
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register(UserDto dto,CancellationToken cancellation)
        {
            await _userService.RegisterAsync(dto, cancellation);
            return Ok("User registered successfully.");
        }
    }
}
