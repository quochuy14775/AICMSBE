using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class Mark
    {
        [Key]
        public long Id { get; set; }

        public double? Score { get; set; }

        public long StudentId { get; set; }
        [ForeignKey("StudentId")]
        public Student Student { get; set; }

        public long CourseId { get; set; }
        [ForeignKey("CourseId")]
        public Course Course { get; set; }

        public long MarkColumnId { get; set; }
        [ForeignKey("MarkColumnId")]
        public MarkColumn MarkColumn { get; set; }

        public bool IsActive { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}