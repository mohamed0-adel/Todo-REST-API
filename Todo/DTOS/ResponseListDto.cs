using System.ComponentModel.DataAnnotations;

namespace Todo.DTOS
{
    public class ResponseListDto
    {
        
        public int Id { get; set; }

       
        public string Title { get; set; } = string.Empty;

      
        public string? Description { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? DueDate { get; set; }
          

        public bool IsCompleted { get; set; }
        public TodoPriority Priority { get; set; }
    }
}
