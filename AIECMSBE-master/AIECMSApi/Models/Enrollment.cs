using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class Enrollment
    {
        public long Id { get; set; } // Primary key
        public long StudentId { get; set; } // Foreign key to Student
        [ForeignKey("StudentId")]
        public Student Student { get; set; }
        public long CourseId { get; set; } // Foreign key to Course
        [ForeignKey("CourseId")]
        public Course Course { get; set; }
        public DateTime EnrollmentDate { get; set; } = DateTime.UtcNow; // Date of enrollment
        public bool IsActive { get; set; } = true; // Indicates if the enrollment is active
    }
}
