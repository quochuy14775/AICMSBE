using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class LearningPath
    {
        [Key]
        public long Id { get; set; }
        public long CurriculumId { get; set; }
        [ForeignKey("CurriculumId")]
        public Curriculum Curriculum { get; set; }
        public long SubjectId { get; set; }
        [ForeignKey("SubjectId")]
        public Subject Subject { get; set; }
        public int Level { get; set; } // Level of the subject in the curriculum
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
} 