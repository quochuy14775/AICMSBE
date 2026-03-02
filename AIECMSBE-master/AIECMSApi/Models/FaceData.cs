using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class FaceData
    {
        [Key]
        public long Id { get; set; }
        public long UserId { get; set; } // Foreign key to User (Teacher or Student)
        [ForeignKey("UserId")]
        public User? User { get; set; }
        [Column(TypeName = "varbinary(max)")]
        public byte[]? ImageFrontal { get; set; }
        [Column(TypeName = "varbinary(max)")]
        public byte[]? ImageLeft { get; set; }
        [Column(TypeName = "varbinary(max)")]
        public byte[]? ImageRight { get; set; }
        [Column(TypeName = "varbinary(max)")]
        public byte[]? ImageUp { get; set; }
        [Column(TypeName = "varbinary(max)")]
        public byte[]? ImageDown { get; set; }
        public string? EmbeddingFrontal { get; set; } // vẫn có thể lưu JSON chuỗi

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}