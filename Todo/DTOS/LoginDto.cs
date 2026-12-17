using System.ComponentModel.DataAnnotations;

namespace Todo.DTOS
{
    public class LoginDto
    {
        [Required]
        [EmailAddress]
        [MaxLength(256)]
        public string Email { get; set; }
        [Required]

        [MaxLength(256)]
        public string Password { get; set; }
    }
}
