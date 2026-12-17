using Todo.Models;

namespace Todo.repos.IUser1
{
    public interface IUserRepo
    {
        Task<User?> GetByEmail(
            string email,
            CancellationToken cancellationToken = default);

        Task<bool> EmailExistsAsync(
            string email,
            CancellationToken cancellationToken = default);

        void Add(User user);
    }
}