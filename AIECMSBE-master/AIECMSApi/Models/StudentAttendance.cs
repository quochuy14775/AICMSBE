using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class StudentAttendance
    {
        [Key]
        public long Id { get; set; }
        public long StudentId { get; set; } // Foreign key to Student
        [ForeignKey("StudentId")]
        public Student Student { get; set; }
        public long ScheduleId { get; set; } // Foreign key to Schedule
        [ForeignKey("ScheduleId")]
        public Schedule Schedule { get; set; }
        public DateTime AttendanceTime { get; set; }
        public bool IsPresent { get; set; }
        public string VerificationMethod { get; set; } // e.g., Facial Recognition
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
} 