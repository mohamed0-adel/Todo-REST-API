using Todo.Models;

namespace Todo.Services
{
    public interface IJwtService
    {
        public string GenerateToken(User user);
    }
}
