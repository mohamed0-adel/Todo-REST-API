using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Todo.DTOS;
using Todo.Models;
using Todo.repos.IUser1;
using Todo.UnitOfWorkFolder;

namespace Todo.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepo _userRepo;

        private readonly IPasswordHasher<User> _passwordHasher;

        private readonly IJwtService _jwtService;

        private readonly IUnitOfWork _unitOfWork;

        public UserService(
            IUserRepo userRepo,
            IPasswordHasher<User> passwordHasher,
            IJwtService jwtService,
            IUnitOfWork unitOfWork)
        {
            _userRepo = userRepo;

            _passwordHasher = passwordHasher;

            _jwtService = jwtService;

            _unitOfWork = unitOfWork;
        }

        // LOGIN

        public async Task<LoginResult?> LoginAsync(
            LoginDto dto,
            CancellationToken cancellation)
        {
            var email = dto.Email
                .Trim()
                .ToLowerInvariant();

            var user = await _userRepo.GetByEmail(
                email,
                cancellation);

            if (user == null)
                return null;

            var result =
                _passwordHasher.VerifyHashedPassword(
                    user,
                    user.Password,
                    dto.Password);

            if (result == PasswordVerificationResult.Failed)
                return null;

            if (result ==
                PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.Password = _passwordHasher.HashPassword(
                    user,
                    dto.Password);

                await _unitOfWork.SaveChangesAsync(
                    cancellation);
            }

            var token = _jwtService.GenerateToken(user);

            return new LoginResult(
                token,
                user.Name,
                user.Email);
        }

        // REGISTER

        public async Task RegisterAsync(
            UserDto dto,
            CancellationToken cancellationToken = default)
        {
            var email = dto.Email
                .Trim()
                .ToLowerInvariant();

            var emailExists =
                await _userRepo.EmailExistsAsync(
                    email,
                    cancellationToken);

            if (emailExists)
            {
                throw new DuplicateEmailException(
                    "Email already exists.");
            }

            var user = new User
            {
                Name = dto.Name.Trim(),
                Email = email
            };

            user.Password = _passwordHasher.HashPassword(
                user,
                dto.Password);

            _userRepo.Add(user);

            try
            {
                await _unitOfWork.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException sqlException &&
                      (sqlException.Number == 2601 ||
                       sqlException.Number == 2627))
            {
                throw new DuplicateEmailException(
                    "Email already exists.");
            }
        }
    }
}