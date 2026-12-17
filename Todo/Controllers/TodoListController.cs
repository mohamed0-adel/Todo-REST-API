
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using Todo.DTOS;
using Todo.Services;

namespace Todo.Controllers
{
    [EnableRateLimiting("Fixed")]
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class TodoListController : ControllerBase
    {
        private readonly ITodoListService _todoListService;

        public TodoListController(ITodoListService todoListService)
        {
            _todoListService = todoListService;
        }

        private int GetUserId()
        {
            return int.Parse(
                User.FindFirst(ClaimTypes.NameIdentifier)!.Value
            );
        }

        [HttpGet]
        public async Task<IActionResult> GetAllTodoList([FromQuery] TodoQueryDto parameter, CancellationToken cancellationToken = default)
        {
            var (result, error) = await _todoListService.GetAllTodoListAsync(GetUserId(), parameter, cancellationToken);
            return error == null ? Ok(result) : BadRequest(error);
        }

   
        [HttpGet("{id}")]
        public async Task<IActionResult> GetTodoById(int id, CancellationToken cancellationToken = default)
        {
            var todo = await _todoListService.GetTodoByIdAsync(id, GetUserId(), cancellationToken);

            if (todo == null)
                return NotFound();

            return Ok(todo);
        }

        [HttpPost]
        public async Task<IActionResult> AddTodoList(InputTodoListDto dto, CancellationToken cancellationToken = default)
        {
            var created = await _todoListService.AddTodoListAsync(dto, GetUserId(), cancellationToken);

            return CreatedAtAction(nameof(GetTodoById), new { id = created.Id }, created);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateTodoList(int id, UpdateDto dto, CancellationToken cancellationToken = default)
        {
            var updated = await _todoListService.UpdateTodoListAsync(
                id,
                dto,
                GetUserId(),
                cancellationToken
            );

            if (!updated)
                return NotFound();

            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTodoList(int id, CancellationToken cancellationToken = default)
        {
            var deleted = await _todoListService.DeleteTodoListAsync(
                id,
                GetUserId(),
                cancellationToken
            );

            if (!deleted)
                return NotFound();

            return NoContent();
        }
    }
}
