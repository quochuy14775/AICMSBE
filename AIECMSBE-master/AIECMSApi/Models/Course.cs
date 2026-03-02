using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using AIECMSApi.Models.Enums;

namespace AIECMSApi.Models
{
    public class Course
    {
        [Key]
        public long Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public long SubjectId { get; set; } // Foreign key to Subject
        [ForeignKey("SubjectId")]
        public Subject Subject { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public CourseStatus Status { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public bool IsDeleted { get; set; } = false;
        public bool IsActive { get; set; } = true;

        // Main teacher responsible for the course
        public long MainTeacherId { get; set; }
        [ForeignKey("MainTeacherId")]
        public Teacher MainTeacher { get; set; }

        // Navigation property for Schedules
        public ICollection<Schedule> Schedules { get; set; }
    }
} 