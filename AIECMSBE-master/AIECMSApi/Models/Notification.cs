using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class Notification
    {
        [Key]
        public long Id { get; set; }
        public long UserId { get; set; } // Foreign key to User
        [ForeignKey("UserId")]
        public User User { get; set; }
        public string Message { get; set; }
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
} 