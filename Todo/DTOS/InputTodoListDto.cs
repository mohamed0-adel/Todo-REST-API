using System.ComponentModel.DataAnnotations;

namespace Todo.DTOS
{
    public class InputTodoListDto
    {
        [Required]
        [MaxLength(100)]
        public string Title { get; set; } = string.Empty;

    
        [MaxLength(400)]
        public string? Description { get; set; }= string.Empty;

        public DateTime? DueDate { get; set; }
        public TodoPriority Priority { get; set; } = TodoPriority.Medium;



    }
}
