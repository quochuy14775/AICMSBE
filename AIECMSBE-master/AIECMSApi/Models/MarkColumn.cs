using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class MarkColumn
    {
        [Key]
        public long Id { get; set; }

        public required string Name { get; set; }

        public double Weight { get; set; }

        public double MaxScore { get; set; }

        public long MarkTypeId { get; set; }
        [ForeignKey("MarkTypeId")]
        public MarkType MarkType { get; set; }

        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}