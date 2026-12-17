using Todo.DTOS;
using Todo.Models;

namespace Todo.repos.TodoListRepo
{
    public interface ITodoListRepo
    {
        void AddTodoList(TodoList todo);

        Task<PagedResult<ResponseListDto>> GetAllTodoListAsync(
            int userId,
            TodoQueryDto parameters , CancellationToken cancellation);
        


        Task<bool> UpdateTodoListAsync(int id, UpdateDto updateDto, int userId, CancellationToken cancellationToken = default);

        Task<bool> DeleteTodoListAsync(int id, int userId, CancellationToken cancellationToken = default);

        Task<ResponseListDto?> GetTodoByIdAsync(int id, int userId, CancellationToken cancellationToken = default);

    }
}
