using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIECMSApi.Models
{
    public class TeacherAttendance
    {
        [Key]
        public long Id { get; set; }
        public long TeacherId { get; set; } // Foreign key to Teacher
        [ForeignKey("TeacherId")]
        public Teacher Teacher { get; set; }
        public long ScheduleId { get; set; } // Foreign key to Schedule
        [ForeignKey("ScheduleId")]
        public Schedule Schedule { get; set; }
        public DateTime? CheckInTime { get; set; }
        public bool IsPresent { get; set; }
        public string? VerificationMethod { get; set; } // e.g., QR Code, Facial Recognition
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public string? Status { get; set; } // NotYet, Attended, Lated, Absent, Reported, etc.
        public DateTime? ReportTime { get; set; }
        public string? ReportReason { get; set; }
        public string? ReportStatus { get; set; } // Pending, Approved, Rejected
        public long? ReviewedByAcademicManagerId { get; set; }
        public DateTime? ReviewTime { get; set; }
    }
} 