using Todo.DTOS;
using Todo.Exceptions;
using Todo.Models;
using Todo.repos.TodoListRepo;
using Todo.UnitOfWorkFolder;

namespace Todo.Services
{
    public class TodoListService : ITodoListService
    {
        private readonly ITodoListRepo _todoListRepo;
         private readonly IUnitOfWork _unitOfWork;
        public TodoListService(ITodoListRepo todoListRepo, IUnitOfWork unitOfWork)
        {
            _todoListRepo = todoListRepo;
            _unitOfWork = unitOfWork;
        }

        public async Task<(PagedResult<ResponseListDto>? Result, string? Error)> GetAllTodoListAsync(
            int userId, TodoQueryDto parameters, CancellationToken cancellationToken)
        {
            var error = ValidatePagination(parameters.PageNumber, parameters.PageSize);
          
            if (error != null)
                return (null, error);
            if (parameters.Priority.HasValue && !Enum.IsDefined(typeof(TodoPriority), parameters.Priority.Value))
                return (null, "Invalid priority value.");

            if (string.IsNullOrWhiteSpace(parameters.SortBy))
                return (null, "SortBy is required.");

            var sortBy = parameters.SortBy.Trim().ToLowerInvariant();
            if (sortBy != "id" && sortBy != "title")
                return (null, "SortBy must be id or title.");
            parameters.SortBy = sortBy;
            var result = await _todoListRepo.GetAllTodoListAsync(userId, parameters, cancellationToken);
            return (result, null);
        }

  

        public Task<ResponseListDto?> GetTodoByIdAsync(int id, int userId, CancellationToken cancellationToken)
        {
            return _todoListRepo.GetTodoByIdAsync(id, userId, cancellationToken);
        }

        public async Task<ResponseListDto> AddTodoListAsync(
     InputTodoListDto dto,
     int userId,
     CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(dto.Title))
                throw new TodoValidationException("Title is required.", nameof(dto.Title));
            if (dto.Title.Length > 100)
                throw new TodoValidationException("Title must not exceed 100 characters.", nameof(dto.Title));
            if (dto.Description != null && dto.Description.Length > 500)
                throw new TodoValidationException("Description must not exceed 500 characters.", nameof(dto.Description));
            if (dto.Priority < TodoPriority.Low || dto.Priority > TodoPriority.High)
                throw new TodoValidationException("Invalid priority value.", nameof(dto.Priority));

            var todo = new TodoList
            {
                Title = dto.Title,
                Description = dto.Description,
                UserId = userId,
                DueDate = dto.DueDate
                ,
                Priority = dto.Priority
            };

            _todoListRepo.AddTodoList(todo);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new ResponseListDto
            {
                Id = todo.Id,
                Title = todo.Title,
                Description = todo.Description,
                IsCompleted = todo.IsCompleted,
                CreatedAt = todo.CreatedAt,
                DueDate = todo.DueDate
                ,Priority= todo.Priority
            };
        }

        public async Task<bool> UpdateTodoListAsync(int id, UpdateDto dto, int userId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(dto.Title))
                throw new TodoValidationException("Title is required.", nameof(dto.Title));
            if (dto.Title.Length > 100)
                throw new TodoValidationException("Title must not exceed 100 characters.", nameof(dto.Title));
            if (dto.Description != null && dto.Description.Length > 500)
                throw new TodoValidationException("Description must not exceed 500 characters.", nameof(dto.Description));
            if (dto.Priority < TodoPriority.Low || dto.Priority > TodoPriority.High)
                throw new TodoValidationException("Invalid priority value.", nameof(dto.Priority));

            var updated = await _todoListRepo.UpdateTodoListAsync(
         id,
         dto,
         userId,
         cancellationToken);

            if (!updated)
                return false;

            await _unitOfWork.SaveChangesAsync(
                cancellationToken);

            return true;
        }

        public async Task<bool> DeleteTodoListAsync(int id, int userId, CancellationToken cancellationToken)
        {
             var deleted = await _todoListRepo.DeleteTodoListAsync(
        id,
        userId,
        cancellationToken);

            if (!deleted)
                return false;

            await _unitOfWork.SaveChangesAsync(
                cancellationToken);

            return true;
        }

        private static string? ValidatePagination(int pageNumber, int pageSize)
        {
            if (pageNumber <= 0 || pageSize <= 0)
                return "PageNumber and PageSize must be greater than zero.";

            if (pageSize > 100)
                return "Page size must be between 1 and 100";
            long offset = ((long)pageNumber - 1) * pageSize;

            if (offset > int.MaxValue)
                return "Pagination offset exceeds the allowed limit.";
            return null;
        }
    }
}
