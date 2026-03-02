using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Collections.Generic;

namespace AIECMSApi.Models
{
    public class Lesson
    {
        [Key]
        public long Id { get; set; }
        public string Title { get; set; }
        public string? Content { get; set; }
        public long SubjectId { get; set; }
        [ForeignKey("SubjectId")]
        public Subject Subject { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public bool IsDeleted { get; set; } = false;
        public bool IsActive { get; set; } = true;
        // Navigation property: many-to-many with Schedule via join entity
        public ICollection<LessonSchedule> LessonSchedules { get; set; } = new List<LessonSchedule>();
    }
} 