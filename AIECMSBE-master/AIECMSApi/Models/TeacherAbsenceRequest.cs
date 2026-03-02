using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class TeacherAbsenceRequest
    {
        [Key]
        public long Id { get; set; }
        public long TeacherId { get; set; } // Foreign key to Teacher
        [ForeignKey("TeacherId")]
        public Teacher Teacher { get; set; }
        public DateTime RequestDate { get; set; }
        public long ScheduleId { get; set; } // Foreign key to Schedule
        [ForeignKey("ScheduleId")]
        public Schedule Schedule { get; set; }
        public string Reason { get; set; }
        public string Status { get; set; } // e.g., Pending, Approved, Rejected
        public long ReviewedByAcademicManagerId { get; set; } // Foreign key to AcademicManager
        [ForeignKey("ReviewedByAcademicManagerId")]
        public AcademicManager ReviewedByAcademicManager { get; set; }
        public string? Comment { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
} 