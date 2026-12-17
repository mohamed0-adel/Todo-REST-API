
using Microsoft.EntityFrameworkCore;
using Todo.Data;
using Todo.DTOS;
using Todo.Models;
using Todo.UnitOfWorkFolder;

namespace Todo.repos.TodoListRepo
{
    public class TodoListRepo : ITodoListRepo
    {
        private readonly Context _db;
      

        public TodoListRepo(Context db)
        {
            _db = db;
           
        }

        public async Task<PagedResult<ResponseListDto>> GetAllTodoListAsync(
               int userId,
               TodoQueryDto parameters,CancellationToken cancellationToken)
        { 
            var query = _db.TodoLists
                .AsNoTracking()
                .Where(t => t.UserId == userId);
            if (!string.IsNullOrWhiteSpace(parameters.Search))
            {
                string search = parameters.Search.Trim();

                query = query.Where(t =>
                    t.Title.Contains(search) ||
                    (t.Description != null &&
                     t.Description.Contains(search)));
            }

            if (parameters.IsCompleted.HasValue)
            {
                query = query.Where(t =>
                    t.IsCompleted == parameters.IsCompleted.Value);
            }
            switch (parameters.SortBy.ToLower())
            {
                case "title":

                    query = parameters.Descending
                        ? query.OrderByDescending(t => t.Title)
                               .ThenBy(t => t.Id)
                        : query.OrderBy(t => t.Title)
                               .ThenBy(t => t.Id);

                    break;

                case "id":

                default:

                    query = parameters.Descending
                        ? query.OrderByDescending(t => t.Id)
                        : query.OrderBy(t => t.Id);

                    break;
            }
            if (parameters.Priority.HasValue)
            {
                query = query.Where(t => t.Priority == parameters.Priority.Value);
            }
            if (parameters.IsCompleted.HasValue)
            {
                query = query.Where(t => t.IsCompleted == parameters.IsCompleted.Value);
            }
            int totalCount = await query.CountAsync(cancellationToken);
            var items = await query
               
                .Skip((parameters.PageNumber - 1) * parameters.PageSize)
                .Take(parameters.PageSize)
                .Select(t => new ResponseListDto
                {
                    Id = t.Id,
                    Title = t.Title,
                    Description = t.Description,
                    IsCompleted = t.IsCompleted,
                    CreatedAt = t.CreatedAt,
                    DueDate = t.DueDate,
                    Priority =t.Priority
                   
                })
                .ToListAsync(cancellationToken);

            return new PagedResult<ResponseListDto>
            {
                Items = items,
                PageNumber = parameters.PageNumber,
                PageSize = parameters.PageSize,
                TotalCount = totalCount,
                TotalPages = (int)Math.Ceiling(
             totalCount / (double)parameters.PageSize)

            };
        }


        public async Task<ResponseListDto?> GetTodoByIdAsync(int id, int userId, CancellationToken cancellationToken = default)
        {
            return await _db.TodoLists
                .Where(t => t.Id == id && t.UserId == userId)
                .Select(t => new ResponseListDto
                {
                    Id = t.Id,
                    Title = t.Title,
                    Description = t.Description,
                    IsCompleted = t.IsCompleted,
                    CreatedAt = t.CreatedAt,
                    DueDate = t.DueDate
                    ,
                    Priority = t.Priority
                })
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);
        }

        public void AddTodoList(TodoList todo)
        {
            _db.TodoLists.Add(todo);
        }

        public async Task<bool> UpdateTodoListAsync(int id, UpdateDto updateDto, int userId, CancellationToken cancellationToken = default)
        {
            var todoList = await _db.TodoLists.AsNoTracking().FirstOrDefaultAsync(
                t => t.Id == id && t.UserId == userId,cancellationToken
            );

            if (todoList == null)
                return false;

            todoList.Title = updateDto.Title;
            todoList.Description = updateDto.Description;
            todoList.IsCompleted = updateDto.IsCompleted;
            todoList.DueDate = updateDto.DueDate;
            todoList.Priority = updateDto.Priority;

    

            return true;
        }

        public async Task<bool> DeleteTodoListAsync(int id, int userId, CancellationToken cancellationToken = default)
        {
            var todoList = await _db.TodoLists.FirstOrDefaultAsync(
                t => t.Id == id && t.UserId == userId
            );

            if (todoList == null)
                return false;

            _db.TodoLists.Remove(todoList);

         

            return true;
        }
    }
}
