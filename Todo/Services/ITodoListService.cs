using Todo.DTOS;

namespace Todo.Services
{
    public interface ITodoListService
    {
        Task<(PagedResult<ResponseListDto>? Result, string? Error)> GetAllTodoListAsync(
            int userId, TodoQueryDto parameters, CancellationToken cancellationToken);



        Task<ResponseListDto?> GetTodoByIdAsync(int id, int userId, CancellationToken cancellationToken);

        Task<ResponseListDto> AddTodoListAsync(InputTodoListDto dto, int userId, CancellationToken cancellationToken);

        Task<bool> UpdateTodoListAsync(int id, UpdateDto dto, int userId, CancellationToken cancellationToken);

        Task<bool> DeleteTodoListAsync(int id, int userId, CancellationToken cancellationToken);
    }
}
