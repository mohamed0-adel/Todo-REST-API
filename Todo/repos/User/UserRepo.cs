using Microsoft.EntityFrameworkCore;
using Todo.Data;
using Todo.Models;

namespace Todo.repos.IUser1
{
    public class UserRepo : IUserRepo
    {
        private readonly Context _db;

        public UserRepo(Context db)
        {
            _db = db;
        }

        public async Task<User?> GetByEmail(
            string email,
            CancellationToken cancellationToken = default)
        {
            return await _db.Users
                .AsTracking()
                .FirstOrDefaultAsync(
                    u => u.Email == email,
                    cancellationToken);
        }

        public async Task<bool> EmailExistsAsync(
            string email,
            CancellationToken cancellationToken = default)
        {
            return await _db.Users.AnyAsync(
                u => u.Email == email,
                cancellationToken);
        }

        public void Add(User user)
        {
            _db.Users.Add(user);
        }
    }
}