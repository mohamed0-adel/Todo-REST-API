namespace Todo.DTOS
{
    public class TodoQueryDto
    {
        public string? Search { get; set; }

        public bool? IsCompleted { get; set; }
        
        public string SortBy { get; set; } = "id";

        public bool Descending { get; set; } = false;

        public TodoPriority? Priority { get; set; }

        public int PageNumber { get; set; } = 1;

        public int PageSize { get; set; } = 10;
       
    }
}