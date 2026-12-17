using Todo.DTOS;

namespace Todo.Services
{
    public interface IUserService
    {
        Task<LoginResult?> LoginAsync(LoginDto dto, CancellationToken cancellation);

        Task RegisterAsync(UserDto dto,CancellationToken cancellation);
    }

    public record LoginResult(string Token, string Name, string Email);
}
