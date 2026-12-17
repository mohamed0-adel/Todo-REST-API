using System.ComponentModel.DataAnnotations;

namespace Todo.DTOS
{
    public class UserDto
    {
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
        
    }
}
