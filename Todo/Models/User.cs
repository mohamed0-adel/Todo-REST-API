using System.ComponentModel.DataAnnotations;

namespace Todo.Models
{
    public class User
    {

        [Key]
        public int Id { get; set; }
        [Required]
        [MaxLength(50)]
        public string Name { get; set; }
        [Required]
        [EmailAddress]
        [MaxLength(254)]
        public string Email { get; set; }
        [Required]
        [MinLength(15)]
        [MaxLength(256)]
        public string Password { get; set; } = string.Empty;
        public ICollection<TodoList> TodoLists { get; set; } = new List<TodoList>();
    }
}
