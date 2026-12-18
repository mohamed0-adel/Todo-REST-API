using System.ComponentModel.DataAnnotations;

namespace Todo.DTOS
{
    public class UpdateDto
    {
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;
       
        [MaxLength(400)]
        public string? Description { get; set; } = string.Empty;
        public DateTime? DueDate { get; set; }

        public bool IsCompleted { get; set; } = false;
        public TodoPriority Priority { get; set; }
    }
}
