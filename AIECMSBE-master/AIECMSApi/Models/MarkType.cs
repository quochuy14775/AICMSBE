using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class MarkType
    {
        [Key]
        public long Id { get; set; }

        public required string Name { get; set; }

        public string? Description { get; set; }

        public double PassPercentage { get; set; }

        public long SubjectId { get; set; }
        [ForeignKey("SubjectId")]
        public Subject Subject { get; set; }

        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<MarkColumn> MarkColumns { get; set; } = new List<MarkColumn>();
    }
}